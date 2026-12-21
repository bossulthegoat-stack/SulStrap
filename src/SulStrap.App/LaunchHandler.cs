using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SulStrap.Enums;
using SulStrap.Extensions;
using SulStrap.Integrations;
using SulStrap.Integrations.AssetProxy;
using SulStrap.Resources;
using SulStrap.UI;
using SulStrap.UI.Elements.Dialogs;
using SulStrap.UI.Elements.Installer;
using SulStrap.UI.Elements.Settings;
using SulStrap.UI.ViewModels.Settings;
using SulStrap.Utility;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace SulStrap;

public static class LaunchHandler
{
    private static int _portableLaunchActive;

    internal static bool KeepSettingsOpenAfterPlayerLaunch =>
        OperatingSystem.IsWindows() && App.Settings.Prop.KeepSulStrapOpenAfterRobloxLaunch && !App.LaunchSettings.TestModeFlag.Active;

    internal static bool PreserveSettingsWindowForLaunch =>
        OperatingSystem.IsWindows() &&
        ((App.LaunchSettings.RobloxLaunchMode == LaunchMode.Player && KeepSettingsOpenAfterPlayerLaunch)
         || (App.LaunchSettings.MenuFlag.Active && (KeepSettingsOpenAfterPlayerLaunch || App.LaunchSettings.MenuFlag.Data == TaskbarJumpList.HomeView)));

    public static void ProcessNextAction(NextAction action, bool isUnfinishedInstall = false)
    {
        switch (action)
        {
            case NextAction.LaunchSettings:
                App.Logger.WriteLine("LaunchHandler::ProcessNextAction", "Opening settings");
                LaunchSettings();
                break;
            case NextAction.LaunchRoblox:
                App.Logger.WriteLine("LaunchHandler::ProcessNextAction", "Opening Roblox");
                LaunchRoblox(LaunchMode.Player);
                break;
            case NextAction.LaunchRobloxStudio:
                App.Logger.WriteLine("LaunchHandler::ProcessNextAction", "Opening Roblox Studio");
                LaunchRoblox(LaunchMode.Studio);
                break;
            default:
                App.Logger.WriteLine("LaunchHandler::ProcessNextAction", "Closing");
                App.Terminate(isUnfinishedInstall ? ErrorCode.ERROR_INSTALL_USEREXIT : ErrorCode.ERROR_SUCCESS);
                break;
        }
    }

    private static void RunWindowAudit()
    {
        Dictionary<string, byte[]> configuration = SnapshotConfiguration();
        bool passed = false;
        try
        {
            passed = SulStrap.Utility.WindowAudit.Run();
        }
        catch (Exception auditEx)
        {
            App.Logger.WriteLine("WindowAudit", "audit harness failed: " + auditEx);
        }
        RestoreConfiguration(configuration);
        App.Terminate(passed ? ErrorCode.ERROR_SUCCESS : ErrorCode.ERROR_INSTALL_FAILURE);
    }

    private static Dictionary<string, byte[]> SnapshotConfiguration()
    {
        Dictionary<string, byte[]> files = new(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (Directory.Exists(Paths.Config))
            {
                foreach (string file in Directory.GetFiles(Paths.Config))
                    files[file] = File.ReadAllBytes(file);
            }
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("WindowAudit", "Could not snapshot the configuration: " + ex.Message);
        }
        return files;
    }

    private static void RestoreConfiguration(Dictionary<string, byte[]> files)
    {
        if (files.Count == 0)
            return;
        try
        {
            foreach (string file in Directory.GetFiles(Paths.Config))
            {
                if (!files.ContainsKey(file))
                    File.Delete(file);
            }
            foreach (KeyValuePair<string, byte[]> entry in files)
                File.WriteAllBytes(entry.Key, entry.Value);
            App.Settings.Load(false);
            App.State.Load(false);
            App.Logger.WriteLine("WindowAudit", "Restored the configuration from before the audit");
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("WindowAudit", "Could not restore the configuration: " + ex.Message);
        }
    }

    public static void ProcessLaunchArgs()
    {
        if (App.LaunchSettings.ResumeLaunchFlag.Active && App.State.Prop.PendingLaunchMode > 0)
        {
            int pendingMode = App.State.Prop.PendingLaunchMode;
            App.State.Prop.PendingLaunchMode = 0;
            App.State.Save();
            App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Resuming deferred launch as mode " + pendingMode);
            LaunchRoblox((LaunchMode)pendingMode);
            return;
        }
        if (App.LaunchSettings.WindowAuditFlag.Active)
        {
            App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Running window audit");
            Application? auditApplication = Application.Current;
            if (auditApplication == null)
            {
                RunWindowAudit();
                return;
            }
            auditApplication.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(RunWindowAudit));
            return;
        }
        if (App.LaunchSettings.NvApplyFlag.Active)
        {
            string staged = App.LaunchSettings.NvApplyFlag.Data ?? "";
            App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Applying staged NVIDIA profile: " + staged);
            bool applied = false;
            try
            {
                applied = SulStrap.Integrations.NvidiaProfileManager.ApplyStagedFile(staged);
            }
            catch (Exception nvEx)
            {
                App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Staged NVIDIA apply threw: " + nvEx.Message);
            }
            Environment.ExitCode = applied ? 0 : 1;
            App.Terminate(applied ? ErrorCode.ERROR_SUCCESS : ErrorCode.ERROR_INSTALL_FAILURE);
            return;
        }
        if (App.LaunchSettings.NvResetFlag.Active)
        {
            bool reset = false;
            try
            {
                SulStrap.Integrations.Nvidia.NvidiaApplyResult result =
                    App.LaunchSettings.NvResetFlag.Data == "uninstall"
                        ? SulStrap.Integrations.Nvidia.NvidiaProfileInspector.RestoreAppliedSettings()
                        : SulStrap.Integrations.Nvidia.NvidiaProfileInspector.ResetAll();
                reset = result.Ok;
                App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", result.Message);
                foreach (string failure in result.Failures)
                    App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "  " + failure);
            }
            catch (Exception nvEx)
            {
                App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "NVIDIA reset threw: " + nvEx.Message);
            }
            Environment.ExitCode = reset ? 0 : 1;
            App.Terminate(reset ? ErrorCode.ERROR_SUCCESS : ErrorCode.ERROR_INSTALL_FAILURE);
            return;
        }
        if (App.LaunchSettings.TelemetryBlockFlag.Active)
        {
            App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Removing the legacy telemetry block from the hosts file");
            TelemetryBlockCleanup.Remove();
            App.Terminate();
            return;
        }
        if (App.LaunchSettings.FleasionUninstallFlag.Active)
        {
            int code = SulStrap.Utility.Platform.IsWindows
                ? SulStrap.Integrations.FleasionCleanup.RunElevatedCleanup(App.LaunchSettings.FleasionUninstallFlag.Data)
                : 1;
            Environment.ExitCode = code;
            App.Terminate(code == 0 ? ErrorCode.ERROR_SUCCESS : ErrorCode.ERROR_INSTALL_FAILURE);
            return;
        }
        if (App.LaunchSettings.OrcCleanupFlag.Active)
        {
            int code = OrcHostsCleanup.Remove() ? 0 : 1;
            Environment.ExitCode = code;
            App.Terminate(code == 0 ? ErrorCode.ERROR_SUCCESS : ErrorCode.ERROR_INSTALL_FAILURE);
            return;
        }
        if (App.LaunchSettings.DiscordJoinFlag.Active && App.LaunchSettings.RobloxLaunchMode == LaunchMode.None)
        {
            _ = JoinFromDiscordAsync();
            return;
        }
        if (!App.LaunchSettings.WatcherFlag.Active)
        {
            CloseOtherInstances(PreserveSettingsWindowForLaunch);
        }
        if (App.LaunchSettings.UninstallFlag.Active)
        {
            App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Opening uninstaller");
            LaunchUninstaller();
        }
        else if (App.LaunchSettings.MenuFlag.Active)
        {
            App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Opening settings");
            LaunchSettings();
        }
        else if (App.LaunchSettings.WatcherFlag.Active)
        {
            App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Opening watcher");
            LaunchWatcher();
        }
        else if (App.LaunchSettings.RobloxLaunchMode != LaunchMode.None)
        {
            App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", $"Opening bootstrapper ({App.LaunchSettings.RobloxLaunchMode})");
            LaunchRoblox(App.LaunchSettings.RobloxLaunchMode);
        }
        else if (App.LaunchSettings.BloxshadeFlag.Active)
        {
            App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Opening Bloxshade");
            LaunchBloxshadeConfig();
        }
        else if (!App.LaunchSettings.QuietFlag.Active)
        {
            App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Opening menu");
            LaunchMenu();
        }
        else
        {
            App.Logger.WriteLine("LaunchHandler::ProcessLaunchArgs", "Closing (quiet flag active)");
            App.Terminate();
        }
    }

    private static async Task JoinFromDiscordAsync()
    {
        const string LOG_IDENT = "LaunchHandler::JoinFromDiscordAsync";

        App.Logger.WriteLine(LOG_IDENT, "Waiting for the Discord join secret");
        string? deeplink = await DiscordInvites.WaitForJoinAsync();
        Application.Current?.Dispatcher.Invoke(() =>
        {
            if (deeplink == null)
            {
                Frontend.ShowMessageBox(Strings.Discord_Invites_JoinFailed, MessageBoxImage.Warning);
                App.Terminate();
                return;
            }
            App.LaunchSettings.RobloxLaunchMode = LaunchMode.Player;
            App.LaunchSettings.RobloxLaunchArgs = deeplink;
            ProcessLaunchArgs();
        });
    }

    public static void LaunchInstaller()
    {
        InterProcessLock interProcessLock = new InterProcessLock("Installer");
        try
        {
            if (!interProcessLock.IsAcquired)
            {
                Frontend.ShowMessageBox(Strings.Dialog_AlreadyRunning_Installer, MessageBoxImage.Hand);
                App.Terminate();
                return;
            }
            else if (App.LaunchSettings.UninstallFlag.Active)
            {
                Frontend.ShowMessageBox(Strings.Bootstrapper_FirstRunUninstall, MessageBoxImage.Hand);
                App.Terminate(ErrorCode.ERROR_INVALID_FUNCTION);
                return;
            }
            else if (App.LaunchSettings.QuietFlag.Active)
            {
                Installer installer = new Installer();
                if (!installer.CheckInstallLocation())
                {
                    App.Terminate(ErrorCode.ERROR_INSTALL_FAILURE);
                    return;
                }
                try
                {
                    installer.DoInstall();
                }
                catch (Exception ex)
                {
                    App.Logger.WriteException("LaunchHandler::LaunchInstaller", ex);
                    Frontend.ShowMessageBox(ex.Message, MessageBoxImage.Hand);
                    App.Terminate(ErrorCode.ERROR_INSTALL_FAILURE);
                    return;
                }
                interProcessLock.Dispose();
                ProcessLaunchArgs();
            }
            else
            {
                if (new LanguageSelectorDialog().ShowTopLevelDialog() != true)
                {
                    App.Logger.WriteLine(
                        "LaunchHandler::LaunchInstaller",
                        "The language picker was closed without a choice, setup continues in the current language"
                    );
                }
                SulStrap.UI.Elements.Installer.MainWindow mainWindow = new SulStrap.UI.Elements.Installer.MainWindow();
                mainWindow.ShowTopLevelDialog();
                interProcessLock.Dispose();
                ProcessNextAction(mainWindow.CloseAction, !mainWindow.Finished);
            }
        }
        finally
        {
            interProcessLock.Dispose();
        }
    }

    public static async void LaunchUninstaller()
    {
        try
        {
            if (SulStrap.Utility.Platform.IsWindows && !ProcessElevation.IsAdministrator())
            {
                if (ProcessElevation.TryRestartElevated(App.LaunchSettings.Args))
                {
                    App.SoftTerminate();
                    return;
                }
                App.Terminate(ErrorCode.ERROR_CANCELLED);
                return;
            }
            using InterProcessLock interProcessLock = new InterProcessLock("Uninstaller");
            if (!interProcessLock.IsAcquired)
            {
                Frontend.ShowMessageBox(Strings.Dialog_AlreadyRunning_Uninstaller, MessageBoxImage.Hand);
                App.Terminate();
                return;
            }
            UninstallOptions options = UninstallOptions.Default;
            bool flag;
            if (App.LaunchSettings.QuietFlag.Active)
            {
                flag = true;
            }
            else
            {
                UninstallerDialog uninstallerDialog = new UninstallerDialog();
                uninstallerDialog.ShowTopLevelDialog();
                flag = uninstallerDialog.Confirmed;
                options = uninstallerDialog.Options;
            }
            if (!flag)
            {
                App.Terminate();
                return;
            }
            if (!await Installer.DoUninstallAsync(options))
            {
                App.Terminate(ErrorCode.ERROR_INSTALL_FAILURE);
                return;
            }
            Frontend.ShowMessageBox(Strings.Bootstrapper_SuccessfullyUninstalled, MessageBoxImage.Asterisk);
            App.Terminate();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            App.Logger.WriteException("LaunchHandler::LaunchUninstaller", ex);
        }
    }

    public static void LaunchSettings()
    {
        WaitForElevationPredecessor();
        if (OperatingSystem.IsWindows())
            SulStrap.UI.TaskbarJumpList.Apply();
        using InterProcessLock interProcessLock = AcquireSettingsLock();
        if (interProcessLock.IsAcquired)
        {
            App.Logger.WriteLine("LaunchHandler::LaunchSettings", "Creating the settings window");
            SulStrap.UI.Elements.Settings.MainWindow window = new(SavedAccounts.IsRobloxRunning());
            window.RequestStartupView(App.LaunchSettings.MenuFlag.Data);
            Application? application = Application.Current;
            Window? previousMainWindow = null;
            bool ownsLinuxMainWindow = SulStrap.Utility.Platform.UsesLinuxHost && application != null;
            if (ownsLinuxMainWindow)
            {
                previousMainWindow = application!.MainWindow;
                application.MainWindow = window;
            }
            try
            {
                window.ShowTopLevelDialog();
            }
            finally
            {
                if (ownsLinuxMainWindow && ReferenceEquals(application!.MainWindow, window))
                    application.MainWindow = previousMainWindow!;
            }
            return;
        }
        App.Logger.WriteLine("LaunchHandler::LaunchSettings", "Found an already existing menu window");
        if (SulStrap.Utility.Platform.UsesLinuxHost)
        {
            bool raised = SulStrap.Platform.Linux.LinuxWindowInterop.TryRaiseSulStrapWindow(Strings.Menu_Title);
            App.Logger.WriteLine(
                "LaunchHandler::LaunchSettings",
                raised ? "Brought the open SulStrap window to the front" : "The open SulStrap window could not be found on this desktop"
            );
            App.Terminate();
            return;
        }
        if (OperatingSystem.IsMacOS())
        {
            bool raised = false;
            Process[] others = Process.GetProcessesByName("SulStrap");
            try
            {
                foreach (Process other in others)
                {
                    if (other.Id != Environment.ProcessId && SulStrap.Platform.MacOS.MacOSOverlayWindow.ActivateProcess(other.Id))
                        raised = true;
                }
            }
            finally
            {
                foreach (Process other in others)
                    other.Dispose();
            }
            App.Logger.WriteLine(
                "LaunchHandler::LaunchSettings",
                raised ? "Brought the open SulStrap window to the front" : "The open SulStrap window could not be brought to the front"
            );
            App.Terminate();
            return;
        }
        Process[] processesSafe = Utilities.GetProcessesSafe();
        try
        {
            Process? process = processesSafe.FirstOrDefault((Process x) => x.MainWindowTitle == Strings.Menu_Title);
            if (process != null && process.MainWindowHandle != IntPtr.Zero)
            {
                Windows.Win32.PInvoke.SetForegroundWindow(new HWND(process.MainWindowHandle));
                if (SulStrap.UI.TaskbarJumpList.PostOpenView(process.MainWindowHandle, App.LaunchSettings.MenuFlag.Data))
                    App.Logger.WriteLine(
                        "LaunchHandler::LaunchSettings",
                        "Asked the open window to show " + App.LaunchSettings.MenuFlag.Data
                    );
            }
        }
        finally
        {
            Process[] array = processesSafe;
            foreach (Process process2 in array)
            {
                try
                {
                    process2.Dispose();
                }
                catch { }
            }
        }
        App.Terminate();
    }

    private static InterProcessLock AcquireSettingsLock()
    {
        const string LOG_IDENT = "LaunchHandler::AcquireSettingsLock";
        InterProcessLock settingsLock = new InterProcessLock("Settings");
        if (settingsLock.IsAcquired || !OperatingSystem.IsWindows())
            return settingsLock;
        Stopwatch waited = Stopwatch.StartNew();
        while (waited.Elapsed < TimeSpan.FromSeconds(20))
        {
            if (FindVisibleSettingsWindow())
            {
                App.Logger.WriteLine(LOG_IDENT, "Another SulStrap holds the settings window");
                return settingsLock;
            }
            settingsLock.Dispose();
            settingsLock = new InterProcessLock("Settings", TimeSpan.FromMilliseconds(500));
            if (settingsLock.IsAcquired)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Took over the settings lock after {waited.ElapsedMilliseconds} ms from a closing instance");
                return settingsLock;
            }
        }
        App.Logger.WriteLine(LOG_IDENT, "The settings lock is held by an instance with no visible window");
        return settingsLock;
    }

    private static bool FindVisibleSettingsWindow()
    {
        using Process self = Process.GetCurrentProcess();
        Process[] processes = Process.GetProcessesByName(self.ProcessName);
        try
        {
            foreach (Process process in processes)
            {
                try
                {
                    if (process.Id != self.Id && process.MainWindowHandle != IntPtr.Zero && process.MainWindowTitle == Strings.Menu_Title)
                        return true;
                }
                catch (InvalidOperationException)
                {
                }
            }
            return false;
        }
        finally
        {
            foreach (Process process in processes)
                process.Dispose();
        }
    }

    private static void WaitForElevationPredecessor()
    {
        const string LOG_IDENT = "LaunchHandler::WaitForElevationPredecessor";
        if (!int.TryParse(App.LaunchSettings.ElevatedWaitFlag.Data, out int predecessorId)
            || predecessorId <= 0 || predecessorId == Environment.ProcessId)
            return;

        Process[] candidates = [];
        try
        {
            using Process self = Process.GetCurrentProcess();
            candidates = Process.GetProcessesByName(self.ProcessName);
            Process? predecessor = Array.Find(candidates, process => process.Id == predecessorId);
            if (predecessor is { HasExited: false } && predecessor.StartTime <= self.StartTime)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Waiting for previous instance ({predecessorId}) to exit");
                predecessor.WaitForExit(10000);
            }
        }
        catch (InvalidOperationException)
        {
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            App.Logger.WriteException(LOG_IDENT, ex);
        }
        finally
        {
            foreach (Process candidate in candidates)
                candidate.Dispose();
        }
    }

    public static void LaunchMenu()
    {
        LaunchMenuDialog launchMenuDialog = new LaunchMenuDialog();
        launchMenuDialog.ShowTopLevelDialog();
        if (launchMenuDialog.CloseAction == NextAction.LaunchRoblox)
        {
            App.Logger.WriteLine("LaunchHandler::LaunchMenu", "Opening the selected Roblox version");
            MainWindowViewModel.LaunchTarget(MainWindowViewModel.StoredLaunchClient, SulStrap.UI.ViewModels.Installer.LaunchMenuViewModel.StudioSelected);
            return;
        }
        ProcessNextAction(launchMenuDialog.CloseAction);
    }

    public static void LaunchRoblox(LaunchMode launchMode)
    {
        if (launchMode == LaunchMode.None)
        {
            throw new InvalidOperationException("No Roblox launch mode set");
        }
        App.Settings.FlushDeferred();
        App.FastFlags.FlushDeferred();
        if (launchMode == LaunchMode.Player && ShouldKeepCurrentSettingsWindow())
        {
            StartPlayerBesideSettings();
            return;
        }
        if (
            SulStrap.Integrations.Plugins.PluginHost.Invoke(
                "roblox.launch",
                new System.Text.Json.Nodes.JsonObject
                {
                    ["mode"] = launchMode == LaunchMode.Player ? "player" : "studio",
                    ["args"] = App.LaunchSettings.RobloxLaunchArgs,
                }
            )
            is System.Text.Json.Nodes.JsonObject launch
        )
        {
            if (launch["cancel"] is System.Text.Json.Nodes.JsonValue cancel && cancel.TryGetValue(out bool cancelled) && cancelled)
            {
                App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "A plugin cancelled the Roblox launch");
                return;
            }
            if (launch["args"] is System.Text.Json.Nodes.JsonValue args && args.TryGetValue(out string? rewritten) && rewritten != null)
                App.LaunchSettings.RobloxLaunchArgs = rewritten;
        }
        if (!SulStrap.Utility.Platform.SupportsWindowsClient)
        {
            App.LaunchSettings.RobloxLaunchMode = launchMode;
            RunPortableLaunch(launchMode);
            return;
        }
        bool needsAssetWarpCleanup = AssetWarpLegacyCleanup.HasHostsEntries();
        if (needsAssetWarpCleanup && !ProcessElevation.IsAdministrator())
        {
            if (App.LaunchSettings.AdminRetriedFlag.Active)
            {
                App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "Elevation already attempted or declined, continuing launch.");
            }
            else
            {
                App.State.Prop.PendingLaunchMode = (int)launchMode;
                App.State.Save();
                List<string> elevateArgs = ["-resumelaunch", "-adminretried"];
                if (App.LaunchSettings.RobloxLaunchArgs.Length > 0)
                {
                    elevateArgs.Add(launchMode == LaunchMode.Player ? "-player" : "-studio");
                    elevateArgs.Add(App.LaunchSettings.RobloxLaunchArgs);
                }
                App.Logger.WriteLine(
                    "LaunchHandler::LaunchRoblox",
                    "Leftover AssetWarp routing needs administrator access to remove. Requesting elevation to resume launch."
                );
                bool elevated = ProcessElevation.TryRestartElevated(elevateArgs);
                if (elevated)
                {
                    App.SoftTerminate();
                    return;
                }
                App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "User declined elevation. Continuing launch.");
                App.State.Prop.PendingLaunchMode = 0;
                App.State.Save();
            }
        }
        if (needsAssetWarpCleanup)
        {
            if (ProcessElevation.IsAdministrator())
            {
                AssetWarpLegacyCleanup.RemoveHostsEntries();
            }
            if (AssetWarpLegacyCleanup.HasHostsEntries())
            {
                App.Logger.WriteLine(
                    "LaunchHandler::LaunchRoblox",
                    "Leftover AssetWarp routing is still in the hosts file, Roblox assets will fail to load until it is removed"
                );
                if (!App.LaunchSettings.QuietFlag.Active)
                {
                    Frontend.ShowMessageBox(Strings.Bootstrapper_AssetWarpRoutingLeftover, MessageBoxImage.Exclamation);
                }
            }
        }
        App.LaunchSettings.RobloxLaunchMode = launchMode;
        if (!App.LaunchSettings.MatchmakerRejoinFlag.Active)
        {
            try
            {
                if (App.State.Prop.MatchmakerAttempts != null && App.State.Prop.MatchmakerAttempts.Count > 0)
                {
                    App.State.Prop.MatchmakerAttempts.Clear();
                    try
                    {
                        App.State.Save();
                    }
                    catch { }
                    App.Logger.WriteLine(
                        "LaunchHandler::LaunchRoblox",
                        "Fresh user-initiated launch detected cleared stale matchmaker attempt counters"
                    );
                }
            }
            catch { }
        }
        if (SulStrap.Utility.Platform.SupportsWindowsClient && !File.Exists(Path.Combine(Paths.System, "mfplat.dll")))
        {
            Frontend.ShowMessageBox(Strings.Bootstrapper_WMFNotFound, MessageBoxImage.Hand);
            if (!App.LaunchSettings.QuietFlag.Active)
            {
                Utilities.ShellExecute(
                    "https://support.microsoft.com/en-us/topic/media-feature-pack-list-for-windows-n-editions-c1c6fffa-d052-8338-7a79-a4bb980a700a"
                );
            }
            App.Terminate(ErrorCode.ERROR_FILE_NOT_FOUND);
            return;
        }
        if (
            launchMode == LaunchMode.Player
            && App.Settings.Prop.ConfirmLaunches
            && !App.LaunchSettings.MatchmakerRejoinFlag.Active
            && !App.LaunchSettings.OverlayServerJoinFlag.Active
            && (!App.Settings.Prop.IsGameEnabled || string.IsNullOrWhiteSpace(App.Settings.Prop.LaunchGameID))
            && (IsPlayerMutexOpen("Global\\ROBLOX_singletonMutex") || IsPlayerMutexOpen("ROBLOX_singletonMutex"))
            && Frontend.ShowMessageBox(Strings.Bootstrapper_ConfirmLaunch, MessageBoxImage.Exclamation, MessageBoxButton.YesNo)
                != MessageBoxResult.Yes
        )
        {
            App.Terminate();
            return;
        }
        bool flag2 = string.Equals(Environment.GetEnvironmentVariable("SULSTRAP_FORCE_NATIVE"), "1", StringComparison.Ordinal);
        if (!flag2)
        {
            CloseOtherInstances(launchMode == LaunchMode.Player && KeepSettingsOpenAfterPlayerLaunch);
        }
        App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "Initializing bootstrapper");
        Bootstrapper bootstrapper = new(launchMode) { CancellationHandledByCaller = true };
        App.Bootstrapper = bootstrapper;
        Application? application = Application.Current;
        var settingsWindow = application?.Dispatcher.Invoke(
            () => application.Windows.OfType<SulStrap.UI.Elements.Settings.MainWindow>().FirstOrDefault()
        );
        IBootstrapperDialog? bootstrapperDialog = null;
        if (!App.LaunchSettings.QuietFlag.Active && !flag2)
        {
            App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "Initializing bootstrapper dialog");
            bootstrapperDialog = App.Settings.Prop.BootstrapperStyle.GetNew();
            bootstrapper.Dialog = bootstrapperDialog;
            bootstrapperDialog.Bootstrapper = bootstrapper;
        }
        if (App.Settings.Prop.ExclusiveFullscreen && SulStrap.Utility.Platform.IsWindows)
        {
            _ = RobloxFullscreen.WaitAndTriggerFullscreenAsync(bootstrapper.CancellationToken);
        }
        Task.Run(bootstrapper.Run)
            .ContinueWith(
                delegate (Task t)
                {
                    App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "Bootstrapper task has finished");
                    bool cancelled = bootstrapper.UserRequestedCancellation;
                    bool keepSettingsOpen = false;
                    try
                    {
                        if (cancelled)
                        {
                            bootstrapper.StopCancelledLaunch();
                            try
                            {
                                bootstrapperDialog?.CloseBootstrapper();
                            }
                            catch (InvalidOperationException) { }

                            if (settingsWindow != null && application is { Dispatcher.HasShutdownStarted: false })
                                keepSettingsOpen = application.Dispatcher.Invoke(() => application.Windows.Cast<Window>().Contains(settingsWindow));
                            if (keepSettingsOpen)
                                App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "Roblox launch cancelled, keeping the settings window open");
                            else
                                Watcher.ReopenHomeIfEnabled("Roblox launch cancelled");
                        }
                        else if (t.IsFaulted)
                        {
                            App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "An exception occurred when running the bootstrapper");
                            if (t.Exception != null)
                            {
                                App.FinalizeExceptionHandling(t.Exception);
                            }
                        }
                    }
                    finally
                    {
                        if (!keepSettingsOpen)
                            App.SoftTerminate(cancelled ? ErrorCode.ERROR_CANCELLED : ErrorCode.ERROR_SUCCESS);
                    }
                }
            );
        bootstrapperDialog?.ShowBootstrapper();
        App.Logger.WriteLine("LaunchHandler::LaunchRoblox", "Exiting");
    }

    internal static bool ShouldKeepCurrentSettingsWindow()
    {
        if (!KeepSettingsOpenAfterPlayerLaunch || Application.Current is not { } application || application.Dispatcher.HasShutdownStarted)
            return false;

        return application.Dispatcher.Invoke(() => application.Windows.OfType<UI.Elements.Settings.MainWindow>().Any(window => window.IsVisible));
    }

    private static void StartPlayerBesideSettings()
    {
        const string LOG_IDENT = "LaunchHandler::StartPlayerBesideSettings";

        try
        {
            ProcessStartInfo info = new(Paths.LaunchExecutable) { UseShellExecute = false };
            info.ArgumentList.Add("-player");
            if (!string.IsNullOrEmpty(App.LaunchSettings.RobloxLaunchArgs))
                info.ArgumentList.Add(App.LaunchSettings.RobloxLaunchArgs);
            using Process? process = Process.Start(info);
            if (process == null)
                throw new InvalidOperationException("The launch process did not start");
        }
        catch (Exception ex)
        {
            App.Logger.WriteException(LOG_IDENT, ex);
            Frontend.ShowMessageBox(string.Format(Strings.Ui_Shortcuts_LaunchFailed, ex.Message), MessageBoxImage.Error);
        }
    }

    private static bool IsPlayerMutexOpen(string name)
    {
        try
        {
            if (!Mutex.TryOpenExisting(name, out Mutex? mutex))
                return false;
            mutex.Dispose();
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or WaitHandleCannotBeOpenedException)
        {
            return false;
        }
    }

    private static readonly CancellationTokenSource _residentCancellation = new();

    private static int _residentActive;

    private static readonly TaskCompletionSource<bool> PortableSessionEnded = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal static bool PortableSessionActive { get; private set; }

    private static void RunPortableLaunch(LaunchMode launchMode)
    {
        PortableSessionActive = true;
        KeepAliveUntilPortableSessionEnds();
        _ = LaunchPortableRuntimeAsync(launchMode);
    }

    private const string LaunchKeepAliveTitle = "SulStrap Launch";

    private static Window? _launchKeepAliveWindow;

    private static void KeepAliveUntilPortableSessionEnds()
    {
        Application? application = Application.Current;
        if (application is null || !application.Dispatcher.CheckAccess())
        {
            WaitForPortableSession();
            return;
        }

        try
        {
            application.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("LaunchHandler::KeepAliveUntilPortableSessionEnds", "The shutdown mode could not be set: " + ex.Message);
        }

        try
        {
            Window window = new()
            {
                Title = LaunchKeepAliveTitle,
                Width = 1,
                Height = 1,
                Left = -32000,
                Top = -32000,
                ShowInTaskbar = false,
                ShowActivated = false,
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                WindowState = SulStrap.Utility.Platform.UsesLinuxHost
                    ? System.Windows.WindowState.Normal
                    : System.Windows.WindowState.Minimized,
            };
            if (SulStrap.Utility.Platform.UsesLinuxHost)
            {
                SulStrap.Integrations.Overlays.LinuxOverlaySurface.ReleaseMainWindowClaim(window);
            }
            window.Show();
            window.Hide();
            _launchKeepAliveWindow = window;
            application.MainWindow = window;
            SulStrap.UI.LinuxHiddenWindow.Hide(window, LaunchKeepAliveTitle);
            CloseSettingsWindows(application);
            App.Logger.WriteLine("LaunchHandler::KeepAliveUntilPortableSessionEnds", "Holding the session open while Roblox starts");
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("LaunchHandler::KeepAliveUntilPortableSessionEnds", "The session could not be held open: " + ex.Message);
        }

        if (SulStrap.Utility.Platform.UsesLinuxHost)
            SulStrap.UI.LinuxWindowMemory.KeepSessionTrimmed(application.Dispatcher, PortableSessionEnded.Task);

        PortableSessionEnded.Task.ContinueWith(
            delegate
            {
                ReleaseLaunchKeepAlive();
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default
        );
    }

    private static void CloseSettingsWindows(Application application)
    {
        try
        {
            foreach (Window open in application.Windows.OfType<Window>().ToArray())
            {
                if (open is SulStrap.UI.Elements.Settings.MainWindow settings)
                {
                    App.Logger.WriteLine(
                        "LaunchHandler::CloseSettingsWindows",
                        "Closing the SulStrap window so the session runs from the tray"
                    );
                    settings.Close();
                    SulStrap.UI.LinuxWindowMemory.ReleaseAfterClose(settings, compact: true);
                }
            }
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("LaunchHandler::CloseSettingsWindows", "The SulStrap window could not be closed: " + ex.Message);
        }
    }

    private static void ReleaseLaunchKeepAlive()
    {
        SulStrap.UI.LinuxTaskbarPresence.StopForShutdown();
        Window? window = Interlocked.Exchange(ref _launchKeepAliveWindow, null);
        if (window is null)
        {
            return;
        }

        Application? application = Application.Current;
        if (application is null)
        {
            return;
        }

        void close()
        {
            try
            {
                window.Close();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("LaunchHandler::ReleaseLaunchKeepAlive", "The session window could not be closed: " + ex.Message);
            }
        }

        try
        {
            if (application.Dispatcher.CheckAccess())
            {
                close();
            }
            else
            {
                application.Dispatcher.Invoke(close);
            }
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("LaunchHandler::ReleaseLaunchKeepAlive", "The session window could not be reached: " + ex.Message);
        }
    }

    private static void WaitForPortableSession()
    {
        try
        {
            PortableSessionEnded.Task.Wait();
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("LaunchHandler::WaitForPortableSession", "The launch wait ended early: " + ex.Message);
        }
    }

    private const int SoberStartupAttempts = 60;

    private const int SoberExitConfirmations = 5;

    private static async Task<int> WaitForMacProcessAsync(
        string processName,
        DateTime launchRequestedUtc,
        CancellationToken cancellationToken
    )
    {
        for (int attempt = 0; attempt < 120; attempt++)
        {
            int newest = 0;
            DateTime newestStart = DateTime.MinValue;
            foreach (Process process in Process.GetProcessesByName(processName))
            {
                using (process)
                {
                    try
                    {
                        DateTime started = process.StartTime.ToUniversalTime();
                        if (!process.HasExited && started > newestStart && (attempt >= 20 || started >= launchRequestedUtc.AddSeconds(-1)))
                        {
                            newest = process.Id;
                            newestStart = started;
                        }
                    }
                    catch (Exception) { }
                }
            }
            if (newest > 0)
            {
                App.Logger.WriteLine("LaunchHandler::WaitForMacProcessAsync", $"Watching Roblox process {newest}");
                return newest;
            }
            await Task.Delay(500, cancellationToken);
        }
        App.Logger.WriteLine(
            "LaunchHandler::WaitForMacProcessAsync",
            processName + " did not appear in the process list, activity tracking is skipped for this launch"
        );
        return 0;
    }

    private static async Task<bool> WaitForLinuxPlayerExitAsync(bool mocktail, CancellationToken cancellationToken)
    {
        string runtimeName = mocktail ? "Mocktail" : "Sober";
        SulStrap.Platform.Linux.LinuxSoberProcessProbe? probe = mocktail
            ? null
            : new SulStrap.Platform.Linux.LinuxSoberProcessProbe(new SulStrap.Core.SystemProcessService());

        async Task<bool> IsRunningAsync()
        {
            return mocktail
                ? await Task.Run(SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.IsMocktailRunningNow, cancellationToken)
                : await probe!.IsRunningAsync(cancellationToken);
        }

        bool started = false;

        for (int attempt = 0; attempt < SoberStartupAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await IsRunningAsync())
            {
                started = true;
                break;
            }

            if (await SulStrap.Utility.LinuxSessionHandoff.WaitForHandoffAsync(TimeSpan.FromSeconds(1), cancellationToken))
            {
                App.Logger.WriteLine("LaunchHandler::WaitForLinuxPlayerExitAsync", "Another SulStrap launch is taking over the Roblox session");
                return true;
            }
        }

        if (!started)
        {
            App.Logger.WriteLine(
                "LaunchHandler::WaitForLinuxPlayerExitAsync",
                "Roblox never appeared in the process list, falling back to the launch process lifetime"
            );
            return false;
        }

        int missed = 0;
        bool waitingForRejoin = false;

        while (!cancellationToken.IsCancellationRequested)
        {
            if (await IsRunningAsync())
            {
                missed = 0;
                waitingForRejoin = false;
            }
            else if (SulStrap.Integrations.ServerMatchmaker.LinuxRejoinInProgress)
            {
                missed = 0;
                if (!waitingForRejoin)
                {
                    waitingForRejoin = true;
                    App.Logger.WriteLine(
                        "LaunchHandler::WaitForLinuxPlayerExitAsync",
                        runtimeName + " is restarting for a matchmaker rejoin, keeping SulStrap resident"
                    );
                }
            }
            else
            {
                missed++;

                if (missed >= SoberExitConfirmations)
                {
                    return true;
                }

                App.Logger.WriteLine(
                    "LaunchHandler::WaitForLinuxPlayerExitAsync",
                    runtimeName
                        + " was not found on process check "
                        + missed
                        + " of "
                        + SoberExitConfirmations
                        + ", waiting before deciding it closed"
                );
            }

            if (await SulStrap.Utility.LinuxSessionHandoff.WaitForHandoffAsync(TimeSpan.FromSeconds(2), cancellationToken))
            {
                App.Logger.WriteLine("LaunchHandler::WaitForLinuxPlayerExitAsync", "Another SulStrap launch is taking over the Roblox session");
                return true;
            }
        }

        return false;
    }

    private static bool StartStudioResident(int processId)
    {
        try
        {
            SulStrap.Integrations.Studio.StudioIntegration.Start(studioSession: true);
            _ = Task.Run(
                async delegate
                {
                    try
                    {
                        await WaitForStudioExitAsync(processId, _residentCancellation.Token);
                    }
                    catch (OperationCanceledException) { }
                    catch (Exception ex)
                    {
                        App.Logger.WriteLine("LaunchHandler::StartStudioResident", "Waiting for Roblox Studio failed: " + ex.Message);
                    }

                    App.Logger.WriteLine("LaunchHandler::StartStudioResident", "Roblox Studio has exited, shutting down");
                    try
                    {
                        SulStrap.Integrations.Studio.StudioIntegration.Shutdown();
                    }
                    catch (Exception ex)
                    {
                        App.Logger.WriteLine(
                            "LaunchHandler::StartStudioResident",
                            "The Studio integration could not be stopped: " + ex.Message
                        );
                    }

                    if (App.Settings.Prop.CleanerOptions != CleanerOptions.Never)
                    {
                        try
                        {
                            Cleaner.DoCleaning();
                        }
                        catch (Exception ex)
                        {
                            App.Logger.WriteLine("LaunchHandler::StartStudioResident", "The cleaner could not finish: " + ex.Message);
                        }
                    }

                    Volatile.Write(ref _residentActive, 0);
                    Watcher.ReopenSettingsForTestModeOnce();
                    PortableSessionEnded.TrySetResult(true);
                    App.Terminate();
                }
            );

            Volatile.Write(ref _residentActive, 1);
            if (SulStrap.Utility.Platform.UsesLinuxHost)
                SulStrap.UI.LinuxTaskbarPresence.HideWhileSessionRuns();
            App.Logger.WriteLine(
                "LaunchHandler::StartStudioResident",
                "SulStrap is staying resident so the Roblox Studio presence keeps running"
            );
            return true;
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine(
                "LaunchHandler::StartStudioResident",
                "SulStrap could not stay resident for Roblox Studio: " + ex.Message
            );
            return false;
        }
    }

    private static bool IsAnyProcessRunning(string processName) => SulStrap.Utility.ProcessScan.Any(processName);

    private static bool IsProcessAlive(int processId) => SulStrap.Utility.ProcessScan.IsAlive(processId);

    private static async Task WaitForStudioExitAsync(int processId, CancellationToken cancellationToken)
    {
        SulStrap.Platform.Linux.LinuxVinegarProcessProbe probe = new(new SulStrap.Core.SystemProcessService());
        int missed = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            bool running =
                IsProcessAlive(processId)
                || (
                    SulStrap.Utility.Platform.IsMacOS
                        ? IsAnyProcessRunning(SulStrap.Utility.Platform.RobloxStudioProcessName)
                        : await probe.IsRunningAsync(cancellationToken)
                );
            if (running)
            {
                missed = 0;
            }
            else if (++missed >= SoberExitConfirmations)
            {
                return;
            }
            await Task.Delay(2000, cancellationToken);
        }
    }

    private static bool StartResidentWatcher(
        int processId,
        bool isPlayer,
        bool waitForLinuxPlayerExit = false,
        Task<SulStrap.Platform.ProcessExecution>? processCompletion = null,
        bool mocktail = false
    )
    {
        if (SulStrap.Utility.Platform.UsesLinuxHost && !isPlayer)
            return StartStudioResident(processId);

        try
        {
            SulStrap.Models.WatcherData watcherData = new() { ProcessId = processId, AutoclosePids = [] };

            Watcher resident = new(watcherData);
            SulStrap.Integrations.LinuxAutoFullscreen? autoFullscreen = null;

            if (SulStrap.Utility.Platform.UsesLinuxHost && isPlayer)
            {
                System.Windows.Application? application = System.Windows.Application.Current;

                application?.Dispatcher.Invoke(
                    delegate
                    {
                        autoFullscreen = new SulStrap.Integrations.LinuxAutoFullscreen();
                        autoFullscreen.Start();
                    }
                );
            }

            _ = Task.Run(
                async delegate
                {
                    try
                    {
                        Task residentTask = resident.Run();
                        bool playerExitObserved =
                            SulStrap.Utility.Platform.UsesLinuxHost
                            && waitForLinuxPlayerExit
                            && await WaitForLinuxPlayerExitAsync(mocktail, _residentCancellation.Token);
                        if (!playerExitObserved)
                            await residentTask;
                        if (processCompletion != null)
                            await LogRuntimeProcessExitAsync(processCompletion);
                        if (SulStrap.Utility.Platform.IsMacOS)
                            await Task.WhenAny(SulStrap.Integrations.ServerMatchmaker.MacHandoffTask, Task.Delay(20000));
                    }
                    catch (OperationCanceledException) { }
                    catch (Exception ex)
                    {
                        App.Logger.WriteLine(
                            "LaunchHandler::StartResidentWatcher",
                            "The resident watcher stopped unexpectedly: " + ex.Message
                        );
                    }

                    App.Logger.WriteLine("LaunchHandler::StartResidentWatcher", "Roblox has exited, shutting down");
                    if (SulStrap.Utility.Platform.UsesLinuxHost)
                    {
                        SulStrap.Utility.MocktailPerformanceEngine.EndPowerBoostSession();
                        SulStrap.Platform.Linux.LinuxX11CompositorController.EndSession(
                            message => App.Logger.WriteLine("LinuxX11Compositor", message)
                        );
                    }
                    SulStrap.Integrations.Overlays.LinuxGameOverlay.Stop();
                    if (SulStrap.Utility.Platform.IsMacOS && !SulStrap.Integrations.ServerMatchmaker.MacHandoffStarted)
                        SulStrap.Utility.MacRobloxIcon.Restore();
                    try
                    {
                        autoFullscreen?.Dispose();
                    }
                    catch (Exception ex)
                    {
                        App.Logger.WriteLine("LaunchHandler::StartResidentWatcher", "Auto fullscreen could not be released: " + ex.Message);
                    }

                    try
                    {
                        resident.Dispose();
                    }
                    catch (Exception ex)
                    {
                        App.Logger.WriteLine("LaunchHandler::StartResidentWatcher", "The watcher could not be disposed: " + ex.Message);
                    }

                    if (App.Settings.Prop.CleanerOptions != CleanerOptions.Never)
                    {
                        try
                        {
                            Cleaner.DoCleaning();
                        }
                        catch (Exception ex)
                        {
                            App.Logger.WriteLine("LaunchHandler::StartResidentWatcher", "The cleaner could not finish: " + ex.Message);
                        }
                    }

                    if (SulStrap.Utility.Platform.UsesLinuxHost)
                        SulStrap.Utility.LinuxSessionHandoff.ClearResident();
                    Volatile.Write(ref _residentActive, 0);
                    Watcher.ReopenSettingsForTestModeOnce();
                    PortableSessionEnded.TrySetResult(true);
                    App.Terminate();
                }
            );

            if (SulStrap.Utility.Platform.UsesLinuxHost && isPlayer)
                SulStrap.Utility.LinuxSessionHandoff.RegisterResident();
            Volatile.Write(ref _residentActive, 1);
            if (SulStrap.Utility.Platform.UsesLinuxHost)
                SulStrap.UI.LinuxTaskbarPresence.HideWhileSessionRuns();
            App.Logger.WriteLine(
                "LaunchHandler::StartResidentWatcher",
                "SulStrap is staying resident so overlays and integrations keep running"
            );
            return true;
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("LaunchHandler::StartResidentWatcher", "The resident watcher could not start: " + ex.Message);
            return false;
        }
    }

    private static async Task LogRuntimeProcessExitAsync(Task<SulStrap.Platform.ProcessExecution> completion)
    {
        try
        {
            SulStrap.Platform.ProcessExecution result = await completion.ConfigureAwait(false);
            if (result.ExitCode == 0)
                return;

            string error = result.StandardError.Trim();
            if (error.Length > 4096)
                error = error[..4096];
            App.Logger.WriteLine(
                "LaunchHandler::RuntimeProcessExit",
                "Mocktail exited with code " + result.ExitCode + (error.Length > 0 ? ": " + error : string.Empty)
            );
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("LaunchHandler::RuntimeProcessExit", "Mocktail exit diagnostics could not be read: " + ex.Message);
        }
    }

    private static async Task<bool> LaunchRosemaryAsync(
        Bootstrapper bootstrapper,
        SulStrap.Platform.RuntimeKind runtimeKind,
        string launchTarget,
        CancellationToken cancellation
    )
    {
        const string LOG_IDENT = "LaunchHandler::LaunchRosemary";
        bool player = runtimeKind == SulStrap.Platform.RuntimeKind.Player;
        SulStrap.Platform.Linux.RosemaryApplication application = player
            ? SulStrap.Platform.Linux.RosemaryApplication.Player
            : SulStrap.Platform.Linux.RosemaryApplication.Studio;

        SetPortableLaunchStatus("Checking for Rosemary updates");
        SulStrap.Platform.Linux.LinuxRosemary.DownloadSegments = DownloadConfiguration.NormalizeSegments(
            App.Settings.Prop.MaxDownloadSegments
        );
        SulStrap.Platform.Linux.RosemaryRobloxOptions options = new(
            App.Settings.Prop.IsChannelEnabled ? App.Settings.Prop.Channel : null,
            App.Settings.Prop.ForceRobloxReinstall
        );
        System.Diagnostics.Stopwatch prepareClock = System.Diagnostics.Stopwatch.StartNew();
        Task<SulStrap.Platform.OperationResult<string>> runtimeTask = SulStrap.Platform.Linux.LinuxRosemary.EnsureRuntimeAsync(
            SetPortableLaunchStatus,
            cancellation
        );
        Task<SulStrap.Platform.OperationResult<string>> robloxTask = SulStrap.Platform.Linux.LinuxRosemary.EnsureRobloxAsync(
            application,
            options,
            SetPortableLaunchStatus,
            cancellation
        );
        await Task.WhenAll(runtimeTask, robloxTask);
        cancellation.ThrowIfCancellationRequested();
        SulStrap.Platform.OperationResult<string> runtime = runtimeTask.Result;
        SulStrap.Platform.OperationResult<string> roblox = robloxTask.Result;
        if (!runtime.Succeeded || runtime.Value is null)
        {
            ShowPortableLaunchFailure(runtime.Failure?.Message ?? "Rosemary could not be installed.");
            return false;
        }
        App.Logger.WriteLine(
            LOG_IDENT,
            "Using Rosemary " + SulStrap.Platform.Linux.LinuxRosemary.InstalledRuntimeVersion + " from " + runtime.Value
        );
        if (player && roblox.Failure?.Code == "RobloxRunning")
        {
            if (!await CloseRosemaryPlayerAsync(cancellation))
                return false;
            roblox = await SulStrap.Platform.Linux.LinuxRosemary.EnsureRobloxAsync(
                application,
                options,
                SetPortableLaunchStatus,
                cancellation
            );
        }
        if (!roblox.Succeeded || roblox.Value is null)
        {
            ShowPortableLaunchFailure(
                roblox.Failure?.Code == "RobloxRunning"
                    ? Strings.Accounts_CloseRobloxFailed
                    : roblox.Failure?.Message ?? "Roblox could not be installed."
            );
            return false;
        }
        if (player && !await CloseRosemaryPlayerAsync(cancellation))
            return false;
        App.Logger.WriteLine(
            LOG_IDENT,
            "Rosemary and Roblox were ready in " + prepareClock.ElapsedMilliseconds + " ms"
        );
        if (App.Settings.Prop.ForceRobloxReinstall)
        {
            App.Settings.Prop.ForceRobloxReinstall = false;
            App.Settings.Save();
        }
        string robloxVersion = SulStrap.Platform.Linux.LinuxRosemary.InstalledRobloxVersion(application) ?? "";
        App.Logger.WriteLine(
            LOG_IDENT,
            "Using macOS " + (player ? "Roblox " : "Roblox Studio ") + robloxVersion + " from " + roblox.Value
        );

        SetPortableLaunchStatus(Strings.Bootstrapper_Status_Configuring);
        try
        {
            if (player)
            {
                App.FastFlags.RestoreAssetWarpPreloadFlags();
                try
                {
                    Directory.CreateDirectory(SulStrap.Platform.Linux.LinuxRosemary.GuestRobloxRoot);
                    App.GlobalSettings.Load();
                    if (!File.Exists(App.GlobalSettings.FileLocation) && !App.GlobalSettings.Save())
                        App.Logger.WriteLine(LOG_IDENT, "Roblox's global settings file could not be created");
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, "Roblox's global settings could not be prepared: " + ex.Message);
                }
            }
            App.FastFlags.Save();
            SulStrap.Platform.MacOS.MacOSRobloxInstaller.WriteClientSettings(
                roblox.Value,
                bootstrapper.FastFlagsAllowedForThisLaunch() ? App.FastFlags.FileLocation : null
            );
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine(LOG_IDENT, "FastFlags could not be applied: " + ex.Message);
        }
        try
        {
            await bootstrapper.PrepareMacLaunchAsync(roblox.Value, robloxVersion, cancellation);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine(LOG_IDENT, "Mods could not be applied: " + ex.Message);
        }

        cancellation.ThrowIfCancellationRequested();
        SetPortableLaunchStatus(Strings.Bootstrapper_Status_Starting);
        Dictionary<string, string> environment = new(SulStrap.Utility.LinuxRuntimeChoice.RosemaryEnvironment(), StringComparer.Ordinal);
        IReadOnlyDictionary<string, string>? overlay = player ? SulStrap.Integrations.Overlays.LinuxGameOverlay.PrepareLaunch() : null;
        if (overlay != null)
        {
            foreach ((string name, string value) in overlay)
                environment[name] = value;
        }
        bool residentStarted = false;
        try
        {
            ProcessStartInfo startInfo = SulStrap.Platform.Linux.LinuxRosemary.CreateLaunch(
                runtime.Value,
                application,
                launchTarget,
                environment
            );
            Process? started;
            try
            {
                started = Process.Start(startInfo);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                ShowPortableLaunchFailure(Strings.Dialog_PlayerError_FailedLaunch);
                return false;
            }
            using Process? process = started;
            if (process == null)
            {
                ShowPortableLaunchFailure(Strings.Dialog_PlayerError_FailedLaunch);
                return false;
            }

            int processId = await ObserveRosemaryStartupAsync(process, application, cancellation);
            if (processId == 0)
            {
                App.Logger.WriteLine(LOG_IDENT, "Rosemary exited during startup with code " + process.ExitCode);
                ShowPortableLaunchFailure(Strings.Dialog_PlayerError_FailedLaunch);
                return false;
            }

            App.Logger.WriteLine(LOG_IDENT, "Rosemary accepted the Roblox launch request as process " + processId);
            ClosePortableLaunchDialog();
            if (overlay != null)
                SulStrap.Integrations.Overlays.LinuxGameOverlay.Start();
            residentStarted = StartResidentWatcher(processId, player);
            return residentStarted;
        }
        finally
        {
            if (!residentStarted && overlay != null)
                SulStrap.Integrations.Overlays.LinuxGameOverlay.Stop();
        }
    }

    private static async Task<bool> CloseRosemaryPlayerAsync(CancellationToken cancellation)
    {
        const string LOG_IDENT = "LaunchHandler::CloseRosemaryPlayer";
        var application = SulStrap.Platform.Linux.RosemaryApplication.Player;
        if (SulStrap.Platform.Linux.LinuxRosemary.RunningProcessIds(application).Count == 0)
            return true;

        SetPortableLaunchStatus("Closing the current Roblox session");
        if (await SulStrap.Platform.Linux.LinuxRosemary.CloseAsync(application, cancellation))
            return true;

        App.Logger.WriteLine(LOG_IDENT, "The previous Rosemary session did not exit");
        ShowPortableLaunchFailure(Strings.Accounts_CloseRobloxFailed);
        return false;
    }

    private static async Task<int> ObserveRosemaryStartupAsync(
        Process process,
        SulStrap.Platform.Linux.RosemaryApplication application,
        CancellationToken cancellation
    )
    {
        using CancellationTokenSource observation = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        observation.CancelAfter(TimeSpan.FromMilliseconds(750));
        try
        {
            await process.WaitForExitAsync(observation.Token);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            if (!process.HasExited)
                return process.Id;
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill();
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            throw;
        }
        return process.ExitCode == 0
            ? SulStrap.Platform.Linux.LinuxRosemary.RunningProcessIds(application).FirstOrDefault()
            : 0;
    }

    private static async Task LaunchPortableRuntimeAsync(LaunchMode launchMode)
    {
        if (Interlocked.CompareExchange(ref _portableLaunchActive, 1, 0) != 0)
        {
            ShowPortableLaunchFailure("A Roblox launch is already in progress.");
            return;
        }

        IDisposable? soberLaunchLease = null;
        bool restarting = false;
        bool stayResident = false;
        bool soberStartupStatusInstalled = false;
        bool mocktailStartupStatusInstalled = false;
        CancellationToken cancellation = CancellationToken.None;
        CancellationTokenRegistration cancelRequested = default;

        try
        {
            SulStrap.Platform.IPlatformHost? host = SulStrap.Utility.Platform.RuntimeHost;
            if (host == null)
            {
                ShowPortableLaunchFailure("Roblox runtime services are not available on this platform.");
                return;
            }

            if (host is SulStrap.Platform.Linux.LinuxPlatformHost linuxHost)
            {
                linuxHost.SelectPlayerRuntime(
                    SulStrap.Utility.LinuxRuntimeChoice.PlayerRuntime,
                    App.Settings.Prop.MocktailExecutablePath
                );
            }

            SulStrap.Platform.RuntimeKind runtimeKind =
                launchMode == LaunchMode.Player ? SulStrap.Platform.RuntimeKind.Player : SulStrap.Platform.RuntimeKind.Studio;
            bool rosemary = SulStrap.Utility.Platform.UsesLinuxHost && SulStrap.Utility.LinuxRuntimeChoice.UsesRosemary(launchMode);
            bool mocktail = SulStrap.Utility.Platform.UsesLinuxHost && SulStrap.Utility.LinuxRuntimeChoice.UsesMocktail(launchMode);
            bool sober = runtimeKind == SulStrap.Platform.RuntimeKind.Player && !rosemary && !mocktail;
            if (SulStrap.Utility.Platform.UsesLinuxHost && (sober || mocktail))
            {
                soberLaunchLease = mocktail
                    ? SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.TryAcquireLaunchLease()
                    : SulStrap.Platform.Linux.LinuxSoberRuntimeProvider.TryAcquireLaunchLease();
                if (soberLaunchLease is null)
                {
                    string runtimeLabel = mocktail ? "Mocktail" : "Sober";
                    ShowPortableLaunchFailure("Another SulStrap process is already starting " + runtimeLabel + ". Wait for that launch to finish.");
                    return;
                }
            }
            string launchTarget = App.LaunchSettings.RobloxLaunchArgs;
            if (string.IsNullOrWhiteSpace(launchTarget))
            {
                launchTarget =
                    runtimeKind == SulStrap.Platform.RuntimeKind.Player ? "roblox://experiences/start" : "roblox-studio://launch";
            }
            Bootstrapper? linuxBootstrapper = null;
            if (SulStrap.Utility.Platform.UsesLinuxHost || OperatingSystem.IsMacOS())
            {
                linuxBootstrapper = new(launchMode) { CancellationHandledByCaller = true };
                cancellation = linuxBootstrapper.CancellationToken;
                cancelRequested = cancellation.Register(OnPortableLaunchCancelRequested);
                ShowPortableLaunchDialog(linuxBootstrapper);
            }
            string rewrittenTarget = await Bootstrapper.RewriteSulStrapMatchmakerBeforeDispatchAsync(
                launchTarget,
                launchMode,
                cancellation,
                SulStrap.Utility.Platform.UsesLinuxHost ? ShowPortableMatchmakerSearch : null
            );
            cancellation.ThrowIfCancellationRequested();
            if (!string.Equals(rewrittenTarget, launchTarget, StringComparison.Ordinal))
            {
                launchTarget = rewrittenTarget;
                App.LaunchSettings.RobloxLaunchArgs = rewrittenTarget;
            }
            if (SulStrap.Utility.Platform.UsesLinuxHost && (sober || mocktail))
                App.Logger.WriteLine(
                    "LaunchHandler::LaunchPortableRuntime",
                    SulStrap.Platform.Linux.SoberLaunchLink.Describe(App.LaunchSettings.RobloxLaunchArgs.Length > 0 ? launchTarget : null)
                );

            if (rosemary && linuxBootstrapper is not null)
            {
                if (await linuxBootstrapper.TryUpdateLauncherAsync())
                    return;
                cancellation.ThrowIfCancellationRequested();
                stayResident = await LaunchRosemaryAsync(linuxBootstrapper, runtimeKind, launchTarget, cancellation);
                return;
            }

            if (SulStrap.Utility.Platform.UsesLinuxHost && linuxBootstrapper is not null)
            {
                Bootstrapper bootstrapper = linuxBootstrapper;
                if (await bootstrapper.TryUpdateLauncherAsync())
                {
                    return;
                }
                cancellation.ThrowIfCancellationRequested();
                if (mocktail)
                {
                    SetPortableLaunchStatus("Closing the current Roblox session");
                    await SulStrap.Utility.LinuxSessionHandoff.RequestHandoffAsync(cancellation);
                    cancellation.ThrowIfCancellationRequested();
                    if (
                        SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.IsMocktailRunningNow()
                        && !await SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.TryCloseMocktailAsync(cancellation)
                    )
                    {
                        cancellation.ThrowIfCancellationRequested();
                        ShowPortableLaunchFailure("The current Mocktail session could not be closed. Close Mocktail and try joining again.");
                        return;
                    }
                }
                else if (runtimeKind == SulStrap.Platform.RuntimeKind.Player)
                {
                    SetPortableLaunchStatus("Closing the current Roblox session");
                    await SulStrap.Utility.LinuxSessionHandoff.RequestHandoffAsync(cancellation);
                    cancellation.ThrowIfCancellationRequested();
                    SulStrap.Platform.Linux.LinuxSoberRuntimeProvider.ForceX11Session =
                        SulStrap.Integrations.Overlays.OverlaySettings.RequiresLinuxX11Session
                        && !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY"));
                    App.Logger.WriteLine(
                        "LaunchHandler::LaunchPortableRuntime",
                        SulStrap.Integrations.Overlays.OverlaySettings.DescribeLinuxSoberSession(
                            SulStrap.Platform.Linux.LinuxSoberRuntimeProvider.ForceX11Session
                        )
                    );
                    SulStrap.Platform.Linux.LinuxSoberRuntimeProvider.LauncherCommand =
                        await SulStrap.Utility.SoberLauncherCommand.ResolveAsync(App.Settings.Prop.SoberLauncher, cancellation);
                    await PrepareLinuxEffectLayersAsync();
                    SulStrap.Utility.LinuxNvidiaSettings.Choices nvidiaChoices = await PrepareLinuxNvidiaSettingsAsync();
                    cancellation.ThrowIfCancellationRequested();
                    SetPortableLaunchStatus("Closing the current Roblox session");
                    if (!await SulStrap.Platform.Linux.LinuxSoberRuntimeProvider.TryCloseSoberAsync(cancellation))
                    {
                        cancellation.ThrowIfCancellationRequested();
                        ShowPortableLaunchFailure("The current Sober session could not be closed. Close Sober and try joining again.");
                        return;
                    }
                    SulStrap.Utility.LinuxNvidiaSettings.ApplyFrameRateLimit(nvidiaChoices);
                    try
                    {
                        SetPortableLaunchStatus(Strings.Bootstrapper_Status_Configuring);
                        await bootstrapper.PrepareLinuxLaunchAsync(cancellation);
                    }
                    catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        App.Logger.WriteLine(
                            "LaunchHandler::LaunchPortableRuntime",
                            "Linux modifications could not be prepared: " + ex.Message
                        );
                    }
                }
                else
                {
                    try
                    {
                        SetPortableLaunchStatus(Strings.Bootstrapper_Status_Configuring);
                        await bootstrapper.PrepareLinuxStudioLaunchAsync(cancellation);
                    }
                    catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        App.Logger.WriteLine(
                            "LaunchHandler::LaunchPortableRuntime",
                            "Studio modifications could not be prepared: " + ex.Message
                        );
                    }
                }

                SulStrap.Platform.IRobloxRuntimeProvider provider =
                    runtimeKind == SulStrap.Platform.RuntimeKind.Player ? host.PlayerRuntime : host.StudioRuntime;
                SetPortableLaunchStatus(Strings.Bootstrapper_Status_Connecting);
                SulStrap.Platform.RuntimeInstallation installation = await provider.FindInstallationAsync(cancellation);
                if (runtimeKind == SulStrap.Platform.RuntimeKind.Player && mocktail)
                {
                    installation = await Bootstrapper.EnsureMocktailReadyAsync(
                        provider,
                        installation,
                        host,
                        SetPortableLaunchStatus,
                        cancellation
                    );
                }
                else if (runtimeKind == SulStrap.Platform.RuntimeKind.Player)
                {
                    installation = await Bootstrapper.EnsureSoberInstalledAsync(
                        provider,
                        installation,
                        host,
                        SetPortableLaunchStatus,
                        cancellation
                    );
                }
                else if (runtimeKind == SulStrap.Platform.RuntimeKind.Studio)
                {
                    installation = await Bootstrapper.EnsureVinegarInstalledAsync(
                        provider,
                        installation,
                        host,
                        SetPortableLaunchStatus,
                        cancellation
                    );
                }
                cancellation.ThrowIfCancellationRequested();
                if (!installation.Capability.IsAvailable)
                {
                    ShowPortableLaunchFailure(
                        string.IsNullOrWhiteSpace(installation.Capability.Reason)
                            ? Strings.Dialog_PlayerError_FailedLaunch
                            : installation.Capability.Reason
                    );
                    return;
                }

                bool usesFlatpakRuntime =
                    (runtimeKind == SulStrap.Platform.RuntimeKind.Player && !mocktail)
                    || (mocktail && string.Equals(installation.Provider, "Mocktail (Flatpak)", StringComparison.Ordinal))
                    || (runtimeKind == SulStrap.Platform.RuntimeKind.Studio && string.Equals(installation.Provider, "Vinegar Flatpak", StringComparison.Ordinal));
                if (usesFlatpakRuntime)
                {
                    await SulStrap.Platform.Linux.LinuxFlatpakNvidiaDriver.EnsureInstalledAsync(
                        host.Processes,
                        SetPortableLaunchStatus,
                        message => App.Logger.WriteLine("LaunchHandler::FlatpakNvidiaDriver", message),
                        cancellation
                    );
                    cancellation.ThrowIfCancellationRequested();
                }

                if (mocktail)
                {
                    bool mocktailFlatpak = string.Equals(installation.Provider, "Mocktail (Flatpak)", StringComparison.Ordinal);
                    SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.ForceX11Session =
                        SulStrap.Integrations.Overlays.OverlaySettings.RequiresLinuxX11Session
                        && !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY"));
                    App.Logger.WriteLine(
                        "LaunchHandler::LaunchPortableRuntime",
                        SulStrap.Integrations.Overlays.OverlaySettings.DescribeLinuxSoberSession(
                            SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.ForceX11Session
                        )
                    );
                    SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.LauncherCommand =
                        await SulStrap.Utility.SoberLauncherCommand.ResolveAsync(
                            App.Settings.Prop.SoberLauncher,
                            mocktailFlatpak,
                            mocktailFlatpak ? SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.ApplicationId : null,
                            cancellation
                        );
                    await PrepareLinuxEffectLayersAsync(forMocktail: true, flatpak: mocktailFlatpak);
                    SulStrap.Utility.LinuxNvidiaSettings.Choices mocktailNvidiaChoices = await PrepareLinuxNvidiaSettingsAsync(
                        forMocktail: true,
                        flatpak: mocktailFlatpak
                    );
                    cancellation.ThrowIfCancellationRequested();
                    SulStrap.Utility.LinuxNvidiaSettings.ApplyFrameRateLimit(mocktailNvidiaChoices);
                    try
                    {
                        SetPortableLaunchStatus(Strings.Bootstrapper_Status_Configuring);
                        await bootstrapper.PrepareLinuxLaunchAsync(cancellation);
                    }
                    catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        App.Logger.WriteLine(
                            "LaunchHandler::LaunchPortableRuntime",
                            "Linux modifications could not be prepared: " + ex.Message
                        );
                    }
                    await SulStrap.Utility.MocktailConfiguration.PrepareLaunchAsync(mocktailFlatpak, cancellation);
                }

                if (
                    !mocktail
                    &&
                    runtimeKind == SulStrap.Platform.RuntimeKind.Player
                    && !await SulStrap.Platform.Linux.LinuxSoberRuntimeProvider.IsRobloxPackageInstalledAsync(cancellation)
                )
                {
                    SetPortableLaunchStatus("Downloading Sober");
                    App.Logger.WriteLine(
                        "LaunchHandler::FirstRun",
                        "Roblox is not downloaded yet, fetching it before applying settings and mods"
                    );

                    bool downloaded = await SulStrap.Platform.Linux.LinuxSoberRuntimeProvider.TryDownloadRobloxPackageAsync(
                        cancellation,
                        SetPortableLaunchStatus,
                        ClosePortableLaunchDialog
                    );

                    App.Logger.WriteLine(
                        "LaunchHandler::FirstRun",
                        downloaded
                            ? "Roblox downloaded, settings and mods will apply on this launch"
                            : "Roblox did not finish downloading in Sober"
                    );
                    cancellation.ThrowIfCancellationRequested();
                    if (!downloaded)
                    {
                        ShowPortableLaunchFailure(
                            "Sober has not finished downloading Roblox yet. Finish the setup in the Sober window, then launch again."
                        );
                        return;
                    }
                }

                if (
                    !mocktail
                    &&
                    runtimeKind == SulStrap.Platform.RuntimeKind.Player
                    && await SulStrap.Platform.Linux.LinuxSoberRuntimeProvider.NeedsSandboxRefreshAsync(cancellation)
                )
                {
                    if (App.LaunchSettings.SoberRefreshFlag.Active)
                    {
                        ShowPortableLaunchFailure(
                            "Sober's folder is unavailable in this Flatpak session. Check Sober filesystem permissions and restart SulStrap."
                        );
                        return;
                    }
                    App.Logger.WriteLine(
                        "LaunchHandler::LaunchPortableRuntime",
                        "Refreshing Flatpak filesystem access after Sober installation"
                    );
                    ClosePortableLaunchDialog();
                    soberLaunchLease?.Dispose();
                    soberLaunchLease = null;
                    List<string> resumeArguments = ["-soberrefresh", "-player", launchTarget];
                    if (App.LaunchSettings.QuietFlag.Active)
                        resumeArguments.Add("-quiet");
                    if (!(restarting = App.RestartApplication(resumeArguments, closeRuntime: false)))
                        ShowPortableLaunchFailure("SulStrap could not refresh access to Sober. Close SulStrap and launch it again.");
                    return;
                }

                if (runtimeKind == SulStrap.Platform.RuntimeKind.Player && !File.Exists(App.GlobalSettings.FileLocation))
                {
                    App.GlobalSettings.Load();
                    if (!App.GlobalSettings.Save())
                    {
                        ShowPortableLaunchFailure(
                            "Roblox's settings file could not be created. Check write access to the runtime data folder."
                        );
                        return;
                    }
                }

                if (runtimeKind == SulStrap.Platform.RuntimeKind.Player)
                    Bootstrapper.ReapplyFpsUnlocker();

                cancellation.ThrowIfCancellationRequested();
                SetPortableLaunchStatus(Strings.Bootstrapper_Status_Configuring);
                SulStrap.Platform.Linux.LinuxRuntimeConfiguration configuration =
                    SulStrap.Platform.Linux.LinuxRuntimeConfiguration.CreateDefault(Paths.Mods, host.Processes);
                SulStrap.Platform.OperationResult prepared = await configuration.PrepareAsync(
                    installation,
                    SulStrap.Utility.SoberConfigurationMapper.CreatePlayerOptions(App.Settings.Prop, bootstrapper.PreparedLinuxControllerTextures),
                    SulStrap.Utility.VinegarConfigurationMapper.CreateStudioOptions(App.Settings.Prop)
                );
                if (!prepared.Succeeded)
                {
                    ShowPortableLaunchFailure(prepared.Failure?.Message ?? "Linux runtime preparation failed.");
                    return;
                }

                if (configuration.AddedAssets.Count > 0)
                {
                    App.Logger.WriteLine(
                        "LaunchHandler::LaunchPortableRuntime",
                        configuration.AddedAssets.Count
                            + " mod files were added to the Roblox package: "
                            + string.Join(", ", configuration.AddedAssets.Take(20))
                    );
                }

                if (configuration.SkippedAssets.Count > 0)
                {
                    App.Logger.WriteLine(
                        "LaunchHandler::LaunchPortableRuntime",
                        configuration.SkippedAssets.Count
                            + " mod files have no matching asset in the installed Roblox package and were not applied: "
                            + string.Join(", ", configuration.SkippedAssets.Take(20))
                    );
                }
                if (configuration.ConflictingAssets.Count > 0)
                {
                    App.Logger.WriteLine(
                        "LaunchHandler::LaunchPortableRuntime",
                        configuration.ConflictingAssets.Count
                            + " mod files were skipped because an overlay path already exists: "
                            + string.Join(", ", configuration.ConflictingAssets.Take(20))
                    );
                }
            }

            if (OperatingSystem.IsMacOS() && linuxBootstrapper is not null && await linuxBootstrapper.TryUpdateLauncherAsync())
                return;

            if (OperatingSystem.IsMacOS() && linuxBootstrapper is not null)
            {
                SulStrap.Platform.IRobloxRuntimeProvider provider =
                    runtimeKind == SulStrap.Platform.RuntimeKind.Player ? host.PlayerRuntime : host.StudioRuntime;
                SulStrap.Platform.RuntimeInstallation installation = await provider.FindInstallationAsync(cancellation);
                SulStrap.Platform.MacOS.MacOSRobloxInstaller installer = new(host.Processes);
                SulStrap.Platform.MacOS.MacInstallOptions installOptions = new(
                    DownloadConfiguration.NormalizeSegments(App.Settings.Prop.MaxDownloadSegments),
                    DownloadConfiguration.NormalizeBuffer(App.Settings.Prop.DownloadBufferKb) * 1024,
                    App.Settings.Prop.PreferredMirror,
                    App.Settings.Prop.IsChannelEnabled ? App.Settings.Prop.Channel : null,
                    App.Settings.Prop.ForceRobloxReinstall
                );
                SulStrap.Platform.OperationResult<string> ensured = await installer.EnsureLatestAsync(
                    runtimeKind,
                    installation.Location,
                    SetPortableLaunchStatus,
                    installOptions,
                    cancellation
                );
                cancellation.ThrowIfCancellationRequested();
                if (!ensured.Succeeded || ensured.Value is null)
                {
                    ShowPortableLaunchFailure(ensured.Failure?.Message ?? "Roblox could not be installed.");
                    return;
                }
                if (App.Settings.Prop.ForceRobloxReinstall)
                {
                    App.Settings.Prop.ForceRobloxReinstall = false;
                    App.Settings.Save();
                }
                App.Logger.WriteLine("LaunchHandler::LaunchPortableRuntime", "Using " + ensured.Value);
                if (App.LaunchSettings.NoLaunchFlag.Active)
                {
                    App.Terminate();
                    return;
                }

                SetPortableLaunchStatus(Strings.Bootstrapper_Status_Configuring);
                try
                {
                    if (runtimeKind == SulStrap.Platform.RuntimeKind.Player)
                    {
                        App.FastFlags.RestoreAssetWarpPreloadFlags();
                        if (!File.Exists(App.GlobalSettings.FileLocation))
                        {
                            App.GlobalSettings.Load();
                            if (!App.GlobalSettings.Save())
                                App.Logger.WriteLine(
                                    "LaunchHandler::LaunchPortableRuntime",
                                    "Roblox's global settings file could not be created"
                                );
                        }
                    }
                    App.FastFlags.Save();
                    SulStrap.Platform.MacOS.MacOSRobloxInstaller.WriteClientSettings(
                        ensured.Value,
                        linuxBootstrapper.FastFlagsAllowedForThisLaunch() ? App.FastFlags.FileLocation : null
                    );
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine("LaunchHandler::LaunchPortableRuntime", "FastFlags could not be applied: " + ex.Message);
                }
                try
                {
                    string robloxVersion = await installer.ReadBundleVersionAsync(ensured.Value, cancellation) ?? "";
                    await linuxBootstrapper.PrepareMacLaunchAsync(ensured.Value, robloxVersion, cancellation);
                    if (runtimeKind == SulStrap.Platform.RuntimeKind.Player)
                        SulStrap.Utility.MacRobloxIcon.Restore(ensured.Value);
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine("LaunchHandler::LaunchPortableRuntime", "Mods could not be applied: " + ex.Message);
                }
            }

            cancellation.ThrowIfCancellationRequested();
            SetPortableLaunchStatus(Strings.Bootstrapper_Status_Starting);
            if (SulStrap.Utility.Platform.UsesLinuxHost && sober)
            {
                SulStrap.Platform.Linux.LinuxSoberRuntimeProvider.StartupStatus = message =>
                {
                    App.Logger.WriteLine("LaunchHandler::SoberStartup", message);
                    SetPortableLaunchStatus(message);
                };
                soberStartupStatusInstalled = true;
            }
            else if (SulStrap.Utility.Platform.UsesLinuxHost && mocktail)
            {
                SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.StartupStatus = message =>
                {
                    App.Logger.WriteLine("LaunchHandler::MocktailStartup", message);
                    SetPortableLaunchStatus(message);
                };
                mocktailStartupStatusInstalled = true;
                SulStrap.Utility.MocktailPerformanceEngine.BeginPowerBoostSession();
            }
            if (SulStrap.Utility.Platform.UsesLinuxHost && runtimeKind == SulStrap.Platform.RuntimeKind.Player)
            {
                SulStrap.Platform.Linux.LinuxX11CompositorController.BeginSession(
                    (SulStrap.Platform.Linux.LinuxX11CompositorMode)Math.Clamp(App.Settings.Prop.LinuxX11CompositorMode, 0, 2),
                    message => App.Logger.WriteLine("LinuxX11Compositor", message)
                );
            }
            if (OperatingSystem.IsMacOS() && runtimeKind == SulStrap.Platform.RuntimeKind.Player)
            {
                SulStrap.Utility.MacRobloxProcesses.CloseIdleMenuBarHelpers();
                await PrestartMacVirtualDisplayAsync(cancellation);
            }
            DateTime launchRequestedUtc = DateTime.UtcNow;
            SulStrap.Core.RuntimeLaunchCoordinator coordinator = new(host.PlayerRuntime, host.StudioRuntime);
            SulStrap.Platform.OperationResult<SulStrap.Platform.LaunchSession> result = await coordinator.LaunchAsync(
                runtimeKind,
                launchTarget,
                cancellation
            );
            if (!result.Succeeded || result.Value == null)
            {
                ShowPortableLaunchFailure(result.Failure?.Message ?? "The Roblox runtime did not accept the launch request.");
                return;
            }

            App.Logger.WriteLine("LaunchHandler::LaunchPortableRuntime", result.Value.Provider + " accepted the Roblox launch request");
            ClosePortableLaunchDialog();
            if (
                SulStrap.Utility.Platform.UsesLinuxHost
                && StartResidentWatcher(
                    result.Value.ProcessId,
                    runtimeKind == SulStrap.Platform.RuntimeKind.Player,
                    sober || mocktail,
                    result.Value.ProcessCompletion,
                    mocktail
                )
            )
            {
                stayResident = true;
            }
            else if (
                OperatingSystem.IsMacOS()
                && !(
                    runtimeKind == SulStrap.Platform.RuntimeKind.Player
                    && App.Settings.Prop.LaunchWithoutSulStrap
                    && !App.LaunchSettings.TestModeFlag.Active
                )
            )
            {
                bool player = runtimeKind == SulStrap.Platform.RuntimeKind.Player;
                int runtimeId = await WaitForMacProcessAsync(
                    player ? SulStrap.Utility.Platform.RobloxPlayerProcessName : SulStrap.Utility.Platform.RobloxStudioProcessName,
                    launchRequestedUtc,
                    cancellation
                );
                if (runtimeId > 0 && (player ? StartResidentWatcher(runtimeId, true) : StartStudioResident(runtimeId)))
                    stayResident = true;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            App.Logger.WriteLine("LaunchHandler::LaunchPortableRuntime", "The launch was cancelled");
            ClosePortableLaunchDialog();
        }
        catch (Exception ex)
        {
            ShowPortableLaunchFailure("Roblox could not start: " + ex.Message);
        }
        finally
        {
            if (soberStartupStatusInstalled)
                SulStrap.Platform.Linux.LinuxSoberRuntimeProvider.StartupStatus = null;
            if (mocktailStartupStatusInstalled)
                SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.StartupStatus = null;
            SulStrap.Utility.MacVirtualDisplaySession.TakePrestarted()?.Dispose();
            cancelRequested.Dispose();
            soberLaunchLease?.Dispose();
            Interlocked.Exchange(ref _portableLaunchActive, 0);
            if (!stayResident && !restarting)
            {
                if (SulStrap.Utility.Platform.UsesLinuxHost)
                {
                    SulStrap.Utility.MocktailPerformanceEngine.EndPowerBoostSession();
                    SulStrap.Platform.Linux.LinuxX11CompositorController.EndSession(
                        message => App.Logger.WriteLine("LinuxX11Compositor", message)
                    );
                }
                PortableSessionEnded.TrySetResult(true);
                App.SoftTerminate();
            }
        }
    }

    private static async Task PrestartMacVirtualDisplayAsync(CancellationToken cancellation)
    {
        if (!SulStrap.Utility.MacVirtualDisplaySession.Enabled)
            return;
        Bootstrapper.ReapplyFpsUnlocker();
        SetPortableLaunchStatus(Strings.Bootstrapper_Status_StartingVirtualDisplay);
        SulStrap.Utility.MacVirtualDisplaySession session = new();
        SulStrap.Utility.MacVirtualDisplaySession.Prestart(session);
        session.Start();
        Stopwatch waited = Stopwatch.StartNew();
        bool ready = await session.WaitUntilReadyAsync(TimeSpan.FromSeconds(12), cancellation);
        App.Logger.WriteLine(
            "LaunchHandler::LaunchPortableRuntime",
            (ready ? "The virtual display was ready" : "The virtual display did not start")
                + " after "
                + waited.ElapsedMilliseconds
                + " ms, launching Roblox"
        );
    }

    private static IBootstrapperDialog? _portableDialog;
    private static PortableDownloadStatus? _portableDownloadStatus;

    private sealed class PortableDownloadStatus : Animatable, IDisposable
    {
        private static readonly DependencyProperty MessageProperty = DependencyProperty.Register(
            "Message",
            typeof(string),
            typeof(PortableDownloadStatus),
            new PropertyMetadata(string.Empty, OnMessageChanged)
        );

        private IBootstrapperDialog? _dialog;

        public PortableDownloadStatus(IBootstrapperDialog dialog, string prefix = "Downloading Sober")
        {
            _dialog = dialog;
            StringAnimationUsingKeyFrames animation = new()
            {
                Duration = TimeSpan.FromMilliseconds(1500),
                RepeatBehavior = RepeatBehavior.Forever,
            };
            animation.KeyFrames.Add(new DiscreteStringKeyFrame(prefix + ".", KeyTime.FromTimeSpan(TimeSpan.Zero)));
            animation.KeyFrames.Add(
                new DiscreteStringKeyFrame(prefix + "..", KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(500)))
            );
            animation.KeyFrames.Add(
                new DiscreteStringKeyFrame(prefix + "...", KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1000)))
            );
            dialog.Message = prefix + ".";
            BeginAnimation(MessageProperty, animation);
        }

        private PortableDownloadStatus() { }

        protected override Freezable CreateInstanceCore() => new PortableDownloadStatus();

        private static void OnMessageChanged(DependencyObject owner, DependencyPropertyChangedEventArgs args)
        {
            if (((PortableDownloadStatus)owner)._dialog is { } dialog)
                dialog.Message = (string)args.NewValue;
        }

        public void Dispose()
        {
            _dialog = null;
            BeginAnimation(MessageProperty, null);
        }
    }

    private static readonly char[] anyOf = new[] { '/', '?', '#', '&' };

    private static void OnPortableLaunchCancelRequested()
    {
        SetPortableLaunchStatus("Cancelling");
    }

    private static void ShowMacLauncherTitle(object sender, RoutedEventArgs e)
    {
        if (sender is not Window window)
            return;
        window.Loaded -= ShowMacLauncherTitle;
        Wpf.Ui.Controls.TitleBar? titleBar = FindTitleBar(window);
        if (titleBar is not null && string.IsNullOrEmpty(titleBar.Title))
            titleBar.Title = window.Title;
    }

    private static Wpf.Ui.Controls.TitleBar? FindTitleBar(DependencyObject parent)
    {
        int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is Wpf.Ui.Controls.TitleBar titleBar)
                return titleBar;
            if (FindTitleBar(child) is { } nested)
                return nested;
        }
        return null;
    }

    private static void ShowPortableLaunchDialog(Bootstrapper bootstrapper)
    {
        if (App.LaunchSettings.QuietFlag.Active)
        {
            return;
        }

        Application? application = Application.Current;
        if (application is null)
        {
            return;
        }

        void show()
        {
            try
            {
                IBootstrapperDialog dialog = App.Settings.Prop.BootstrapperStyle.GetNew();
                dialog.Bootstrapper = bootstrapper;
                bootstrapper.Dialog = dialog;
                dialog.CancelEnabled = true;
                dialog.Message = FormatLaunchStatus(Strings.Bootstrapper_Status_Starting);
                _portableDialog = dialog;
                if (dialog is Window window)
                {
                    if (OperatingSystem.IsMacOS())
                        window.Loaded += ShowMacLauncherTitle;
                    window.Show();
                }
                else
                {
                    dialog.ShowBootstrapper();
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("LaunchHandler::ShowPortableLaunchDialog", "The launch dialog could not be shown: " + ex.Message);
            }
        }

        try
        {
            if (application.Dispatcher.CheckAccess())
            {
                show();
            }
            else
            {
                application.Dispatcher.Invoke(show);
            }
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("LaunchHandler::ShowPortableLaunchDialog", "The launch dialog could not be reached: " + ex.Message);
        }
    }

    private static async Task PrepareLinuxEffectLayersAsync(bool forMocktail = false, bool flatpak = true)
    {
        string? flatpakAppId = forMocktail && flatpak ? SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.ApplicationId : null;
        try
        {
            SulStrap.Platform.Linux.LinuxEffectLayers.RefreshState();
            if (SulStrap.Integrations.RiShade.LinuxReShade.ShouldApply
                && (!SulStrap.Integrations.RiShade.LinuxReShade.ShadersInstalled || !SulStrap.Integrations.RiShade.LinuxReShade.CompatibilityChecked))
                await SulStrap.Integrations.RiShade.LinuxReShade.EnsureShadersAsync();
            SulStrap.Platform.Linux.LinuxEffectOptions options = SulStrap.Utility.LinuxEffectMapper.CreateOptions();
            if (App.Settings.Prop.LinuxReShadeEnabled)
                App.Logger.WriteLine(
                    "LaunchHandler::PrepareLinuxEffectLayers",
                    SulStrap.Integrations.RiShade.LinuxReShade.BlockedByRiShade
                        ? "ReShade is skipped because RiShade is on, they cannot share Mocktail"
                        : "ReShade effects: " + (options.ReShadeEffects?.Count ?? 0) + ", depth capture " + (App.Settings.Prop.LinuxReShadeDepth ? "on" : "off")
                            + ", in-game menu " + (string.IsNullOrWhiteSpace(options.OverlayLayerDirectory) ? "unavailable" : "on Home")
                );
            App.Logger.WriteLine(
                "LaunchHandler::PrepareLinuxEffectLayers",
                "RiShade state: RiShadeEnabled=" + App.Settings.Prop.RiShadeEnabled
                    + ", Sky=" + (App.Settings.Prop.RiShadeSky ?? "")
                    + ", Shaders=" + SulStrap.Integrations.RiShade.LinuxRiShadeShaders.BuildShaderSpec()
            );
            Dictionary<string, string>? elixirEnv = SulStrap.Integrations.RiShade.LinuxRiShadeShaders.BuildEnvironment(forMocktail, flatpak);
            if (!options.Enabled)
            {
                if (forMocktail)
                {
                    if (!flatpak)
                    {
                        SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.EffectLayerArguments = [];
                        SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.NativeEffectEnvironment =
                            elixirEnv ?? new Dictionary<string, string>();
                    }
                    else
                    {
                        SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.EffectLayerArguments =
                            elixirEnv is null
                                ? []
                                : SulStrap.Integrations.RiShade.LinuxRiShadeShaders.BuildFlatpakArguments(elixirEnv);
                        SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.NativeEffectEnvironment = new Dictionary<string, string>();
                    }
                }
                else
                {
                    SulStrap.Platform.Linux.LinuxSoberRuntimeProvider.EffectLayerArguments =
                        elixirEnv is null
                            ? []
                            : SulStrap.Integrations.RiShade.LinuxRiShadeShaders.BuildFlatpakArguments(elixirEnv);
                }
                SulStrap.Integrations.Overlays.OverlayHub.SetLinuxHomepageNativeShaderActive(false);
                return;
            }

            if (flatpak)
                await EnsureEffectLayersInstalledAsync(options, flatpakAppId);

            SulStrap.Platform.OperationResult written = SulStrap.Platform.Linux.LinuxEffectLayers.WriteConfiguration(options);
            if (!written.Succeeded)
            {
                App.Logger.WriteLine(
                    "LaunchHandler::PrepareLinuxEffectLayers",
                    written.Failure?.Message ?? "The effect configuration could not be written"
                );
                if (forMocktail)
                {
                    SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.EffectLayerArguments = [];
                    SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.NativeEffectEnvironment = new Dictionary<string, string>();
                }
                else
                {
                    SulStrap.Platform.Linux.LinuxSoberRuntimeProvider.EffectLayerArguments = [];
                }
                return;
            }

            if (forMocktail && !flatpak)
            {
                Dictionary<string, string> nativeEnv = SulStrap.Platform.Linux.LinuxEffectLayers.BuildNativeLaunchEnvironment(options);
                if (elixirEnv is not null)
                {
                    foreach (KeyValuePair<string, string> pair in elixirEnv)
                        nativeEnv[pair.Key] = pair.Value;
                }
                SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.EffectLayerArguments = [];
                SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.NativeEffectEnvironment = nativeEnv;
                SulStrap.Integrations.Overlays.OverlayHub.SetLinuxHomepageNativeShaderActive(
                    !string.IsNullOrWhiteSpace(options.HomepageShader)
                        && (nativeEnv.ContainsKey("ENABLE_VKBASALT") || nativeEnv.ContainsKey("VK_LOADER_LAYERS_ENABLE"))
                        && !nativeEnv.ContainsKey("DISABLE_VKBASALT")
                );
                if (forMocktail && nativeEnv.ContainsKey("DISABLE_VKBASALT"))
                    App.Logger.WriteLine("LaunchHandler::PrepareLinuxEffectLayers", "RiShade excludes vkBasalt from Vulkan because it crashed Mocktail on this system");
                App.Logger.WriteLine(
                    "LaunchHandler::PrepareLinuxEffectLayers",
                    nativeEnv.Count == 0
                        ? "Effects are enabled but the host Vulkan layers are not installed, launching without them"
                        : "Applying " + nativeEnv.Count + " host Vulkan layer variables for the enabled effects"
                );
                return;
            }

            List<string> arguments = [.. SulStrap.Platform.Linux.LinuxEffectLayers.BuildLaunchArguments(options, flatpakAppId)];
            if (elixirEnv?.ContainsKey("VK_LOADER_LAYERS_DISABLE") == true)
                arguments.RemoveAll(argument => argument.StartsWith("--env=ENABLE_VKBASALT=", StringComparison.Ordinal));
            if (elixirEnv is not null)
                arguments.AddRange(SulStrap.Integrations.RiShade.LinuxRiShadeShaders.BuildFlatpakArguments(elixirEnv));
            if (forMocktail)
            {
                SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.EffectLayerArguments = arguments;
                SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.NativeEffectEnvironment = new Dictionary<string, string>();
            }
            else
            {
                SulStrap.Platform.Linux.LinuxSoberRuntimeProvider.EffectLayerArguments = arguments;
            }
            SulStrap.Integrations.Overlays.OverlayHub.SetLinuxHomepageNativeShaderActive(
                !string.IsNullOrWhiteSpace(options.HomepageShader)
                    && SulStrap.Platform.Linux.LinuxEffectLayers.UsesShaderLayer(arguments)
                    && !arguments.Any(argument => argument.Contains("DISABLE_VKBASALT=1", StringComparison.Ordinal))
            );
            if (forMocktail && elixirEnv?.ContainsKey("DISABLE_VKBASALT") == true)
                App.Logger.WriteLine("LaunchHandler::PrepareLinuxEffectLayers", "RiShade excludes vkBasalt from Vulkan because it crashed Mocktail on this system");
            App.Logger.WriteLine(
                "LaunchHandler::PrepareLinuxEffectLayers",
                arguments.Count == 0
                    ? "Effects are enabled but the Vulkan layers are not installed, launching without them"
                    : "Applying " + arguments.Count + " Vulkan layer arguments for the enabled effects"
            );
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("LaunchHandler::PrepareLinuxEffectLayers", "The effect layers could not be prepared: " + ex.Message);
            if (forMocktail)
            {
                SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.EffectLayerArguments = [];
                SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.NativeEffectEnvironment = new Dictionary<string, string>();
            }
            else
            {
                SulStrap.Platform.Linux.LinuxSoberRuntimeProvider.EffectLayerArguments = [];
            }
            SulStrap.Integrations.Overlays.OverlayHub.SetLinuxHomepageNativeShaderActive(false);
        }
    }

    private static async Task<SulStrap.Utility.LinuxNvidiaSettings.Choices> PrepareLinuxNvidiaSettingsAsync(
        bool forMocktail = false,
        bool flatpak = true
    )
    {
        string? flatpakAppId = forMocktail && flatpak ? SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.ApplicationId : null;
        if (forMocktail)
        {
            SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.NvidiaArguments = [];
            SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.NativeNvidiaEnvironment = new Dictionary<string, string>();
        }
        else
        {
            SulStrap.Platform.Linux.LinuxSoberRuntimeProvider.NvidiaArguments = [];
        }
        try
        {
            SulStrap.Utility.LinuxNvidiaSettings.Choices choices = SulStrap.Utility.LinuxNvidiaSettings.Read();
            bool wantsOverlay = SulStrap.Utility.LinuxNvidiaSettings.OverlayConfiguration(choices.Overlay) is not null;
            string overlayLayer = SulStrap.Platform.Linux.LinuxEffectLayers.MangoHudLayerId;
            if (
                flatpak
                && wantsOverlay
                && !SulStrap.Platform.Linux.LinuxEffectLayers.IsInstalled(overlayLayer, flatpakAppId)
                && SulStrap.Utility.Platform.RuntimeHost is { } host
                && !App.LaunchSettings.QuietFlag.Active
            )
            {
                await PromptInstallEffectLayerAsync(
                    host,
                    overlayLayer,
                    "The NVIDIA benchmark overlay needs the MangoHud Vulkan layer. Install it now?",
                    flatpakAppId
                );
            }

            bool overlayInstalled =
                wantsOverlay
                && (
                    flatpak
                        ? SulStrap.Platform.Linux.LinuxEffectLayers.IsInstalled(overlayLayer, flatpakAppId)
                        : SulStrap.Platform.Linux.LinuxEffectLayers.IsHostVulkanLayerInstalled(overlayLayer)
                );
            if (forMocktail && !flatpak)
            {
                Dictionary<string, string> nativeEnv = SulStrap.Utility.LinuxNvidiaSettings.BuildNativeLaunchEnvironment(
                    choices,
                    overlayInstalled
                );
                SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.NativeNvidiaEnvironment = nativeEnv;
                if (nativeEnv.Count > 0 || choices.FrameRateLimit > 0)
                {
                    App.Logger.WriteLine(
                        "LaunchHandler::PrepareLinuxNvidiaSettings",
                        "Applying the NVIDIA settings: " + nativeEnv.Count + " launch variables, frame rate limit " + choices.FrameRateLimit
                    );
                }
                return choices;
            }

            IReadOnlyList<string> arguments = SulStrap.Utility.LinuxNvidiaSettings.BuildLaunchArguments(choices, overlayInstalled);
            if (forMocktail)
                SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.NvidiaArguments = arguments;
            else
                SulStrap.Platform.Linux.LinuxSoberRuntimeProvider.NvidiaArguments = arguments;
            if (arguments.Count > 0 || choices.FrameRateLimit > 0)
            {
                App.Logger.WriteLine(
                    "LaunchHandler::PrepareLinuxNvidiaSettings",
                    "Applying the NVIDIA settings: " + arguments.Count + " launch arguments, frame rate limit " + choices.FrameRateLimit
                );
            }
            return choices;
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("LaunchHandler::PrepareLinuxNvidiaSettings", "The NVIDIA settings could not be prepared: " + ex.Message);
            return SulStrap.Utility.LinuxNvidiaSettings.Choices.None;
        }
    }

    private static async Task EnsureEffectLayersInstalledAsync(
        SulStrap.Platform.Linux.LinuxEffectOptions options,
        string? flatpakAppId = null
    )
    {
        SulStrap.Platform.IPlatformHost? host = SulStrap.Utility.Platform.RuntimeHost;
        if (host is null || App.LaunchSettings.QuietFlag.Active)
        {
            return;
        }

        if (
            options.WantsShaders
            && string.IsNullOrWhiteSpace(options.OverlayLayerDirectory)
            && !SulStrap.Platform.Linux.LinuxEffectLayers.IsInstalled(SulStrap.Platform.Linux.LinuxEffectLayers.ShaderLayerId, flatpakAppId)
        )
        {
            await PromptInstallEffectLayerAsync(
                host,
                SulStrap.Platform.Linux.LinuxEffectLayers.ShaderLayerId,
                "Shader effects and anti aliasing need the vkBasalt Vulkan layer. Install it now?",
                flatpakAppId
            );
        }

        if (
            options.FrameGenMultiplier > 1
            && !SulStrap.Platform.Linux.LinuxEffectLayers.IsInstalled(SulStrap.Platform.Linux.LinuxEffectLayers.FrameGenLayerId, flatpakAppId)
        )
        {
            await PromptInstallEffectLayerAsync(
                host,
                SulStrap.Platform.Linux.LinuxEffectLayers.FrameGenLayerId,
                "Frame generation needs the LSFG Vulkan layer. Install it now?",
                flatpakAppId
            );
        }
    }

    private static async Task PromptInstallEffectLayerAsync(
        SulStrap.Platform.IPlatformHost host,
        string layerId,
        string question,
        string? flatpakAppId = null
    )
    {
        MessageBoxResult answer = Frontend.ShowMessageBox(question, MessageBoxImage.Question, MessageBoxButton.YesNo);
        if (answer != MessageBoxResult.Yes)
        {
            App.Logger.WriteLine("LaunchHandler::EffectLayers", "The user declined installing " + layerId);
            return;
        }

        SetPortableLaunchStatus("Installing the effect layer, this can take a while");
        SulStrap.Platform.OperationResult result = await SulStrap.Platform.Linux.LinuxEffectLayers.InstallAsync(
            host.Processes,
            layerId,
            flatpakAppId,
            CancellationToken.None
        );
        App.Logger.WriteLine(
            "LaunchHandler::EffectLayers",
            result.Succeeded ? layerId + " installed" : (result.Failure?.Message ?? "The effect layer could not be installed")
        );
        if (!result.Succeeded)
            Frontend.ShowMessageBox(
                "The "
                    + (
                        layerId == SulStrap.Platform.Linux.LinuxEffectLayers.ShaderLayerId ? "vkBasalt"
                        : layerId == SulStrap.Platform.Linux.LinuxEffectLayers.MangoHudLayerId ? "MangoHud"
                        : "LSFG"
                    )
                    + " effect layer could not be prepared.\n\n"
                    + (result.Failure?.Message ?? "The installation did not complete")
                    + "\n\nRoblox will start without those effects.",
                MessageBoxImage.Warning
            );
    }

    private static string FormatLaunchStatus(string message)
    {
        return string.IsNullOrEmpty(message) || !message.Contains("{product}", StringComparison.Ordinal)
            ? message
            : message.Replace("{product}", "Roblox", StringComparison.Ordinal);
    }

    private static void ShowPortableMatchmakerSearch()
    {
        SetPortableLaunchStatus("Finding the closest server");
    }

    private static void SetPortableLaunchStatus(string message)
    {
        IBootstrapperDialog? dialog = _portableDialog;
        if (dialog is null)
        {
            return;
        }

        Dispatcher? dispatcher = (dialog as DispatcherObject)?.Dispatcher ?? Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(new Action<string>(SetPortableLaunchStatus), message);
            return;
        }

        try
        {
            if (message is "Downloading Sober" or "Downloading Mocktail")
            {
                _portableDownloadStatus ??= new PortableDownloadStatus(dialog, message);
                return;
            }
            _portableDownloadStatus?.Dispose();
            _portableDownloadStatus = null;
            dialog.Message = FormatLaunchStatus(message);
            int open = message.LastIndexOf('(');
            if (
                open >= 0
                && message.EndsWith("%)", StringComparison.Ordinal)
                && int.TryParse(message.AsSpan(open + 1, message.Length - open - 3), out int percent)
            )
            {
                dialog.ProgressStyle = System.Windows.Forms.ProgressBarStyle.Continuous;
                dialog.ProgressMaximum = 100;
                dialog.ProgressValue = Math.Clamp(percent, 0, 100);
            }
            else if (dialog.ProgressStyle != System.Windows.Forms.ProgressBarStyle.Marquee)
            {
                dialog.ProgressStyle = System.Windows.Forms.ProgressBarStyle.Marquee;
            }
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("LaunchHandler::SetPortableLaunchStatus", "The launch dialog could not be updated: " + ex.Message);
        }
    }

    private static void ClosePortableLaunchDialog()
    {
        IBootstrapperDialog? dialog = Interlocked.Exchange(ref _portableDialog, null);
        if (dialog is null)
        {
            return;
        }

        try
        {
            void close()
            {
                _portableDownloadStatus?.Dispose();
                _portableDownloadStatus = null;
                dialog.CloseBootstrapper();
            }
            Dispatcher? dispatcher = (dialog as DispatcherObject)?.Dispatcher ?? Application.Current?.Dispatcher;
            if (dispatcher is not null && !dispatcher.CheckAccess())
                dispatcher.Invoke(close);
            else
                close();
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("LaunchHandler::ClosePortableLaunchDialog", "The launch dialog could not be closed: " + ex.Message);
        }
    }

    private static void ShowPortableLaunchFailure(string message)
    {
        bool keepDialogOpen = SulStrap.Utility.Platform.UsesLinuxHost;
        if (!keepDialogOpen)
            ClosePortableLaunchDialog();
        App.Logger.WriteLine("LaunchHandler::LaunchPortableRuntime", message);
        void show()
        {
            try
            {
                if (keepDialogOpen && _portableDialog is { } failedDialog)
                {
                    failedDialog.Message = "Roblox could not start";
                    failedDialog.ProgressStyle = System.Windows.Forms.ProgressBarStyle.Continuous;
                    failedDialog.ProgressValue = 0;
                    failedDialog.TaskbarProgressState = System.Windows.Shell.TaskbarItemProgressState.Error;
                    failedDialog.CancelEnabled = false;
                }
                Frontend.ShowMessageBox(message, MessageBoxImage.Hand);
            }
            finally
            {
                if (keepDialogOpen)
                    ClosePortableLaunchDialog();
            }
        }
        Application? application = Application.Current;
        if (application == null || application.Dispatcher.CheckAccess())
        {
            show();
            return;
        }

        application.Dispatcher.Invoke(show);
    }

    internal static void CloseOtherInstances(bool preserveSettings = false)
    {
        try
        {
            using InterProcessLock cleanupLock = new("LaunchCleanup", TimeSpan.FromSeconds(2));
            if (!cleanupLock.IsAcquired)
            {
                App.Logger.WriteLine(
                    "LaunchHandler::CloseOtherInstances",
                    "Another SulStrap launch is already closing its peers, skipping"
                );
                return;
            }
            int processId = Environment.ProcessId;
            Process[] processesByName = Process.GetProcessesByName("SulStrap");
            foreach (Process process in processesByName)
            {
                try
                {
                    if (process.Id == processId || process.MainWindowHandle == IntPtr.Zero)
                    {
                        continue;
                    }
                    if (preserveSettings && process.MainWindowTitle == Strings.Menu_Title)
                        continue;

                    App.Logger.WriteLine("LaunchHandler::CloseOtherInstances", $"Closing other {"SulStrap"} window (pid {process.Id})");
                    if (!process.CloseMainWindow() || !process.WaitForExit(1500))
                    {
                        try
                        {
                            process.Kill();
                            App.Logger.WriteLine("LaunchHandler::CloseOtherInstances", $"Stopped pid {process.Id} because it did not close in time");
                        }
                        catch { }
                        LogDiagnostics.ForgetSession(process.Id);
                    }
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine("LaunchHandler::CloseOtherInstances", $"Couldn't close pid {process.Id}: {ex.Message}");
                }
                finally
                {
                    try
                    {
                        process.Dispose();
                    }
                    catch { }
                }
            }
        }
        catch (Exception ex2)
        {
            App.Logger.WriteLine("LaunchHandler::CloseOtherInstances", "Failed: " + ex2.Message);
        }
    }

    public static async void LaunchWatcher()
    {
        if (SulStrap.Utility.Platform.UsesLinuxHost)
        {
            PortableSessionActive = true;
            KeepAliveUntilPortableSessionEnds();
            SulStrap.UI.LinuxTaskbarPresence.HideWhileSessionRuns();
        }
        Watcher watcher;
        try
        {
            watcher = await Task.Run(() => new Watcher());
        }
        catch (Exception ex)
        {
            App.Logger.WriteException("LaunchHandler::LaunchWatcher", ex);
            App.FinalizeExceptionHandling(ex);
            return;
        }
        _ = Task.Run((Func<Task?>)watcher.Run)
            .ContinueWith(
                delegate (Task t)
                {
                    App.Logger.WriteLine("LaunchHandler::LaunchWatcher", "Watcher task has finished");
                    try
                    {
                        watcher.Dispose();
                    }
                    catch (Exception disposeEx)
                    {
                        App.Logger.WriteException("LaunchHandler::LaunchWatcher", disposeEx);
                    }
                    if (t.IsFaulted)
                    {
                        App.Logger.WriteLine("LaunchHandler::LaunchWatcher", "An exception occurred when running the watcher");
                        if (t.Exception != null)
                        {
                            App.FinalizeExceptionHandling(t.Exception);
                        }
                    }
                    if (App.Settings.Prop.CleanerOptions != CleanerOptions.Never)
                    {
                        Cleaner.DoCleaning();
                    }
                    Watcher.ForceShutdownAfterRobloxExit("LaunchHandler::LaunchWatcher");
                }
            );
    }

    public static void LaunchBloxshadeConfig()
    {
        App.Logger.WriteLine("LaunchHandler::LaunchBloxshade", "Showing unsupported warning");
        new BloxshadeDialog().ShowTopLevelDialog();
        App.SoftTerminate();
    }
}
