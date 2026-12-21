using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;

namespace SulStrap.UI.ViewModels.Installer;

public class InstallViewModel : NotifyPropertyChangedViewModel
{
    private readonly SulStrap.Installer installer = new SulStrap.Installer();

    private readonly string _originalInstallLocation;
    private string _soberInstallStatus = string.Empty;

    private System.Threading.CancellationTokenSource? _soberCancellation;

    public event EventHandler<bool>? SetCanContinueEvent;

    public SulStrap.Models.SettingTasks.ShortcutTask PlayerIconTask { get; }
    public SulStrap.Models.SettingTasks.ShortcutTask StudioIconTask { get; }
    public SulStrap.Models.SettingTasks.ShortcutTask SettingsIconTask { get; }

    internal void SetImport(SulStrap.Utility.BootstrapperImportPlan? plan)
    {
        installer.PendingImport = plan;
    }

    public string InstallLocation
    {
        get { return installer.InstallLocation; }
        set
        {
            if (!string.IsNullOrEmpty(ErrorMessage))
            {
                SetCanContinueEvent?.Invoke(this, e: true);
                installer.InstallLocationError = "";
                OnPropertyChanged(nameof(ErrorMessage));
            }
            installer.InstallLocation = value;
            OnPropertyChanged(nameof(DataFoundMessageVisibility));
        }
    }

    public Visibility DataFoundMessageVisibility
    {
        get
        {
            if (!installer.ExistingDataPresent)
            {
                return Visibility.Collapsed;
            }
            return Visibility.Visible;
        }
    }

    public string ErrorMessage => installer.InstallLocationError;

    public string InstallLocationTitle =>
        SulStrap.Utility.Platform.IsWindows
            ? Strings.Installer_Install_Location_Title
            : Strings.Installer_MacOS_DataLocation_Title;

    public string InstallLocationDescription =>
        SulStrap.Utility.Platform.IsWindows
            ? Strings.Installer_Install_Location_Caption
            : Strings.Installer_Install_DataLocation_Caption;

    public string SoberInstallStatus
    {
        get => _soberInstallStatus;
        private set
        {
            _soberInstallStatus = value;
            OnPropertyChanged(nameof(SoberInstallStatus));
        }
    }

    public void SetSoberInstallStatus(string message)
    {
        SoberInstallStatus = message;
    }

    public bool RosemaryAvailable => SulStrap.Utility.Platform.UsesLinuxHost && SulStrap.Platform.Linux.LinuxRosemary.IsSupportedHost;

    public bool MocktailAvailable => SulStrap.Utility.Platform.UsesLinuxHost && SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.IsSupportedHost;

    private string _selectedLinuxRuntime = SulStrap.Utility.Platform.IsFreeBSD
        ? SulStrap.Utility.LinuxRuntimeChoice.Rosemary
        : SulStrap.Utility.LinuxRuntimeChoice.Sober;

    public bool UseSober
    {
        get => _selectedLinuxRuntime == SulStrap.Utility.LinuxRuntimeChoice.Sober;
        set
        {
            if (value)
                SetSelectedLinuxRuntime(SulStrap.Utility.LinuxRuntimeChoice.Sober);
        }
    }

    public bool UseMocktail
    {
        get => _selectedLinuxRuntime == SulStrap.Utility.LinuxRuntimeChoice.Mocktail;
        set
        {
            if (value && MocktailAvailable)
                SetSelectedLinuxRuntime(SulStrap.Utility.LinuxRuntimeChoice.Mocktail);
        }
    }

    public bool UseRosemary
    {
        get => _selectedLinuxRuntime == SulStrap.Utility.LinuxRuntimeChoice.Rosemary;
        set
        {
            if (value && RosemaryAvailable)
                SetSelectedLinuxRuntime(SulStrap.Utility.LinuxRuntimeChoice.Rosemary);
            else if (!value && _selectedLinuxRuntime == SulStrap.Utility.LinuxRuntimeChoice.Rosemary && !SulStrap.Utility.Platform.IsFreeBSD)
                SetSelectedLinuxRuntime(SulStrap.Utility.LinuxRuntimeChoice.Sober);
        }
    }

    private void SetSelectedLinuxRuntime(string runtime)
    {
        string chosen = SulStrap.Utility.Platform.IsFreeBSD ? SulStrap.Utility.LinuxRuntimeChoice.Rosemary : runtime;
        if (_selectedLinuxRuntime == chosen)
            return;
        _selectedLinuxRuntime = chosen;
        OnPropertyChanged(nameof(UseSober));
        OnPropertyChanged(nameof(UseMocktail));
        OnPropertyChanged(nameof(UseRosemary));
    }

    public bool CreateDesktopShortcuts
    {
        get { return installer.CreateDesktopShortcuts; }
        set { installer.CreateDesktopShortcuts = value; }
    }

    public bool CreateStartMenuShortcuts
    {
        get { return installer.CreateStartMenuShortcuts; }
        set { installer.CreateStartMenuShortcuts = value; }
    }

    public bool ExtractRobloxIcons
    {
        get { return installer.ExtractRobloxIcons; }
        set { installer.ExtractRobloxIcons = value; }
    }

    public bool CreatePlayerShortcut
    {
        get { return installer.CreatePlayerShortcut; }
        set { installer.CreatePlayerShortcut = value; }
    }

    public bool CreateStudioShortcut
    {
        get { return installer.CreateStudioShortcut; }
        set { installer.CreateStudioShortcut = value; }
    }

    public bool CreateSettingsShortcut
    {
        get { return installer.CreateSettingsShortcut; }
        set { installer.CreateSettingsShortcut = value; }
    }

    public ICommand BrowseInstallLocationCommand => new RelayCommand(BrowseInstallLocation);

    public ICommand ResetInstallLocationCommand => new RelayCommand(ResetInstallLocation);

    public InstallViewModel()
    {
        _originalInstallLocation = installer.InstallLocation;
        string suffix = SulStrap.Utility.Shortcut.Suffix;
        PlayerIconTask = new(
            "RobloxPlayer",
            Paths.Desktop,
            SulStrap.Resources.Strings.LaunchMenu_LaunchRoblox + suffix,
            "-player",
            true,
            true
        );
        StudioIconTask = new(
            "RobloxStudio",
            Paths.Desktop,
            SulStrap.Resources.Strings.LaunchMenu_LaunchRobloxStudio + suffix,
            "-studio",
            true,
            true
        );
        SettingsIconTask = new("Settings", Paths.Desktop, SulStrap.Resources.Strings.Menu_Title + suffix, "-settings", true, true);
        installer.FunctionShortcutTasks = [PlayerIconTask, StudioIconTask, SettingsIconTask];
    }

    public async System.Threading.Tasks.Task<bool> DoInstallAsync(Action<string>? report = null)
    {
        if (!installer.CheckInstallLocation())
        {
            SetCanContinueEvent?.Invoke(this, e: false);
            OnPropertyChanged(nameof(ErrorMessage));
            return false;
        }
        try
        {
            PlayerIconTask.ValidateAppearance(CreatePlayerShortcut);
            StudioIconTask.ValidateAppearance(CreateStudioShortcut);
            SettingsIconTask.ValidateAppearance(CreateSettingsShortcut);
            installer.DoInstall();
        }
        catch (Exception ex)
        {
            App.Logger.WriteException("InstallViewModel::DoInstall", ex);
            Frontend.ShowMessageBox(
                string.Format(Strings.Installer_Install_LocationFailed, ex.Message),
                MessageBoxImage.Hand
            );
            SetCanContinueEvent?.Invoke(this, e: true);
            return false;
        }
        if (SulStrap.Utility.Platform.UsesLinuxHost)
        {
            SulStrap.Utility.LinuxRuntimeChoice.SelectDefaults(_selectedLinuxRuntime);
            App.Logger.WriteLine(
                "InstallViewModel::DoInstall",
                UseRosemary ? "Roblox runs through Rosemary"
                : UseMocktail ? "Roblox runs through Mocktail and Vinegar"
                : "Roblox runs through Sober and Vinegar"
            );
        }
        if (SulStrap.Utility.Platform.UsesLinuxHost && UseMocktail)
        {
            SoberInstallStatus = Strings.Installer_Linux_InstallingMocktail;
            using System.Threading.CancellationTokenSource cancellation = new();
            _soberCancellation = cancellation;
            Action<string> status = message =>
            {
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() => SoberInstallStatus = message));
                report?.Invoke(message);
            };
            try
            {
                SulStrap.Core.SystemProcessService processes = new();
                SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider provider = new(processes);
                SulStrap.Platform.RuntimeInstallation current = await provider.FindInstallationAsync(cancellation.Token);
                SulStrap.Platform.OperationResult<string> result = await new SulStrap.Platform.Linux.LinuxMocktailInstaller(
                    processes
                ).EnsureReadyAsync(current, forceReinstall: false, report: status, cancellationToken: cancellation.Token);
                App.Logger.WriteLine(
                    "InstallViewModel::DoInstall",
                    result.Succeeded ? (result.Value ?? "Mocktail installed") : (result.Failure?.Message ?? "Mocktail could not be installed")
                );
                if (!result.Succeeded)
                    Frontend.ShowMessageBox(
                        result.Failure?.Message ?? Strings.Installer_Linux_MocktailInstallFailed,
                        MessageBoxImage.Error,
                        MessageBoxButton.OK
                    );
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                App.Logger.WriteLine("InstallViewModel::DoInstall", "The Mocktail install was cancelled");
                return false;
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("InstallViewModel::DoInstall", ex);
                Frontend.ShowMessageBox(string.Format(Strings.Installer_Linux_MocktailInstallFailedReason, ex.Message), MessageBoxImage.Error, MessageBoxButton.OK);
            }
            finally
            {
                _soberCancellation = null;
            }
        }
        else if (SulStrap.Utility.Platform.UsesLinuxHost && UseRosemary)
        {
            using System.Threading.CancellationTokenSource cancellation = new();
            _soberCancellation = cancellation;
            Action<string> status = message =>
            {
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(() => SoberInstallStatus = message));
                report?.Invoke(message);
            };
            try
            {
                SulStrap.Platform.Linux.LinuxRosemary.DownloadSegments = SulStrap.Utility.DownloadConfiguration.NormalizeSegments(
                    App.Settings.Prop.MaxDownloadSegments
                );
                System.Threading.Tasks.Task<SulStrap.Platform.OperationResult<string>> runtimeTask =
                    SulStrap.Platform.Linux.LinuxRosemary.EnsureRuntimeAsync(status, cancellation.Token);
                System.Threading.Tasks.Task<SulStrap.Platform.OperationResult<string>> robloxTask =
                    SulStrap.Platform.Linux.LinuxRosemary.EnsureRobloxAsync(
                        SulStrap.Platform.Linux.RosemaryApplication.Player,
                        new SulStrap.Platform.Linux.RosemaryRobloxOptions(),
                        status,
                        cancellation.Token
                    );
                await System.Threading.Tasks.Task.WhenAll(runtimeTask, robloxTask);
                SulStrap.Platform.OperationResult<string> runtime = runtimeTask.Result;
                if (!robloxTask.Result.Succeeded)
                    App.Logger.WriteLine(
                        "InstallViewModel::DoInstall",
                        robloxTask.Result.Failure?.Message ?? "macOS Roblox could not be downloaded yet, it downloads on the first launch"
                    );
                App.Logger.WriteLine(
                    "InstallViewModel::DoInstall",
                    runtime.Succeeded ? "Rosemary installed" : (runtime.Failure?.Message ?? "Rosemary could not be installed")
                );
                if (!runtime.Succeeded)
                    Frontend.ShowMessageBox(
                        runtime.Failure?.Code == "RosemaryMissing"
                            ? Strings.Menu_Rosemary_NotInstalledFreeBSD
                            : runtime.Failure?.Message ?? Strings.Installer_Linux_RosemaryInstallFailed,
                        MessageBoxImage.Error,
                        MessageBoxButton.OK
                    );
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                App.Logger.WriteLine("InstallViewModel::DoInstall", "The Rosemary install was cancelled");
                return false;
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("InstallViewModel::DoInstall", ex);
                Frontend.ShowMessageBox(string.Format(Strings.Installer_Linux_RosemaryInstallFailedReason, ex.Message), MessageBoxImage.Error, MessageBoxButton.OK);
            }
            finally
            {
                _soberCancellation = null;
            }
        }
        else if (SulStrap.Utility.Platform.UsesLinuxHost)
        {
            SoberInstallStatus = Strings.Installer_Linux_InstallingSober;
            using System.Threading.CancellationTokenSource cancellation = new();
            _soberCancellation = cancellation;
            try
            {
                SulStrap.Platform.OperationResult result = await new SulStrap.Platform.Linux.LinuxSoberInstaller(
                    new SulStrap.Core.SystemProcessService()
                ).InstallAsync(cancellation.Token, report);
                App.Logger.WriteLine(
                    "InstallViewModel::DoInstall",
                    result.Succeeded ? "Sober installed" : (result.Failure?.Message ?? "Sober could not be installed")
                );
                if (!result.Succeeded)
                    Frontend.ShowMessageBox(
                        result.Failure?.Message ?? Strings.Menu_Sober_Status_InstallFailed,
                        MessageBoxImage.Error,
                        MessageBoxButton.OK
                    );
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                App.Logger.WriteLine("InstallViewModel::DoInstall", "The Sober install was cancelled");
                return false;
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("InstallViewModel::DoInstall", ex);
                Frontend.ShowMessageBox(string.Format(Strings.Installer_Linux_SoberInstallFailedReason, ex.Message), MessageBoxImage.Error, MessageBoxButton.OK);
            }
            finally
            {
                _soberCancellation = null;
            }
        }
        return true;
    }

    public void CancelSoberInstall()
    {
        try
        {
            _soberCancellation?.Cancel();
        }
        catch (ObjectDisposedException) { }
    }

    private void BrowseInstallLocation()
    {
        if (SulStrap.Utility.Platform.UsesLinuxHost)
        {
            Microsoft.Win32.OpenFolderDialog dialog = new()
            {
                Title = Strings.Ui_ChooseInstallLocation,
                InitialDirectory = InstallLocation,
            };
            if (dialog.ShowDialog() == true)
            {
                InstallLocation = dialog.FolderName;
                OnPropertyChanged(nameof(InstallLocation));
            }
            return;
        }

        using FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog();
        if (folderBrowserDialog.ShowDialog() == DialogResult.OK)
        {
            InstallLocation = folderBrowserDialog.SelectedPath;
            OnPropertyChanged(nameof(InstallLocation));
        }
    }

    private void ResetInstallLocation()
    {
        InstallLocation = _originalInstallLocation;
        OnPropertyChanged(nameof(InstallLocation));
    }
}
