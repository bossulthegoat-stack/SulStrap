using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using SulStrap.Integrations;
using SulStrap.Integrations.Nvidia;
using SulStrap.Models;

namespace SulStrap.UI.Elements.Settings.Pages
{
    internal static class NvidiaApplyFlow
    {
        public static async Task<bool> RunAsync(List<NvidiaEditorEntry> entries)
        {
            if (SulStrap.Utility.Platform.UsesLinuxHost)
                return await RunLinuxAsync();

            if (!NvidiaProfileInspector.IsAvailable)
            {
                Frontend.ShowMessageBox(
                    "The NVIDIA driver is not available on this system. " + NvidiaProfileInspector.UnavailableReason,
                    MessageBoxImage.Exclamation
                );
                return false;
            }

            NvidiaApplyResult result = SulStrap.Utility.ProcessElevation.IsAdministrator()
                ? await Task.Run(() => NvidiaProfileManager.ApplyToDriver(entries))
                : await NvidiaProfileManager.ApplyElevatedAsync(entries);

            Frontend.ShowMessageBox(Describe(result), result.Ok ? MessageBoxImage.Asterisk : MessageBoxImage.Exclamation);
            return result.Ok;
        }

        private static async Task<bool> RunLinuxAsync()
        {
            SulStrap.Utility.LinuxNvidiaSettings.Choices choices = SulStrap.Utility.LinuxNvidiaSettings.Read();
            string layer = SulStrap.Platform.Linux.LinuxEffectLayers.MangoHudLayerId;
            bool mocktail = SulStrap.Utility.LinuxRuntimeChoice.PlayerUsesMocktail;
            bool flatpak = !mocktail
                || (SulStrap.Utility.Platform.RuntimeHost is SulStrap.Platform.Linux.LinuxPlatformHost linuxHost && linuxHost.MocktailRuntime.UsesFlatpak);
            string? flatpakAppId = mocktail && flatpak ? SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.ApplicationId : null;
            if (SulStrap.Utility.LinuxNvidiaSettings.OverlayConfiguration(choices.Overlay) is not null)
            {
                if (!flatpak)
                {
                    if (!await Task.Run(() => SulStrap.Platform.Linux.LinuxEffectLayers.IsHostVulkanLayerInstalled(layer)))
                    {
                        Frontend.ShowMessageBox(
                            "The benchmark overlay needs MangoHud installed on your system when using a native Mocktail build.",
                            MessageBoxImage.Exclamation
                        );
                    }
                }
                else if (!await Task.Run(() => SulStrap.Platform.Linux.LinuxEffectLayers.IsInstalled(layer, flatpakAppId)))
                {
                    if (SulStrap.Utility.Platform.RuntimeHost is not { } host)
                    {
                        Frontend.ShowMessageBox(
                            "The benchmark overlay needs the MangoHud Vulkan layer, which could not be installed from here.",
                            MessageBoxImage.Exclamation
                        );
                        return false;
                    }

                    if (
                        Frontend.ShowMessageBox(
                            "The benchmark overlay needs the MangoHud Vulkan layer. Install it now?",
                            MessageBoxImage.Question,
                            MessageBoxButton.YesNo
                        ) == MessageBoxResult.Yes
                    )
                    {
                        SulStrap.Platform.OperationResult installed = await SulStrap.Platform.Linux.LinuxEffectLayers.InstallAsync(
                            host.Processes,
                            layer,
                            flatpakAppId
                        );
                        if (!installed.Succeeded)
                        {
                            Frontend.ShowMessageBox(
                                "The MangoHud layer could not be installed.\n\n"
                                    + (installed.Failure?.Message ?? "The installation did not complete"),
                                MessageBoxImage.Exclamation
                            );
                            return false;
                        }
                    }
                }
            }

            Frontend.ShowMessageBox("The NVIDIA settings were saved. They apply the next time Roblox starts.", MessageBoxImage.Asterisk);
            return true;
        }

        public static string Describe(NvidiaApplyResult result)
        {
            if (result.Failures.Count == 0)
                return result.Message;

            StringBuilder text = new StringBuilder(result.Message);
            text.Append('\n');
            int shown = 0;
            foreach (string failure in result.Failures)
            {
                if (shown++ == 6)
                {
                    text.Append("\n... and ").Append(result.Failures.Count - 6).Append(" more");
                    break;
                }
                text.Append("\n- ").Append(failure);
            }
            return text.ToString();
        }
    }
}
