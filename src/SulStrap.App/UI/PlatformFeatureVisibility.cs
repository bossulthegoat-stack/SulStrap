using System.Windows;
using SulStrap.Platform;

namespace SulStrap.UI;

public static class PlatformFeatureVisibility
{
    public static Visibility Overlay { get; } = Resolve(FeatureId.Overlay);

    public static Visibility GlobalInput { get; } = Resolve(FeatureId.GlobalInput);

    public static Visibility AudioSession { get; } = Resolve(FeatureId.AudioSession);

    public static Visibility Tray { get; } = Resolve(FeatureId.Tray);

    public static Visibility ResourceOptimization { get; } = Resolve(FeatureId.ResourceOptimization);

    public static Visibility TasxOptimization { get; } = SulStrap.Utility.Platform.IsMacOS ? Visibility.Visible : ResourceOptimization;

    public static Visibility FrameGeneration { get; } = Resolve(FeatureId.FrameGeneration);

    public static Visibility VirtualController { get; } = Resolve(FeatureId.VirtualController);

    public static Visibility WindowsIntegration { get; } = SulStrap.Utility.Platform.IsWindows ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility WindowsAndLinuxIntegration { get; } = SulStrap.Utility.Platform.IsMacOS ? Visibility.Collapsed : Visibility.Visible;

    public static Visibility NetworkMtu { get; } = SulStrap.Utility.Platform.IsWindows ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility DesktopBackdrop { get; } =
        SulStrap.Utility.Platform.IsWindows || SulStrap.Utility.Platform.IsMacOS ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility LinuxIntegration { get; } = SulStrap.Utility.Platform.UsesLinuxHost ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility NotLinux { get; } = SulStrap.Utility.Platform.UsesLinuxHost ? Visibility.Collapsed : Visibility.Visible;

    public static Visibility NotMacOS { get; } = SulStrap.Utility.Platform.IsMacOS ? Visibility.Collapsed : Visibility.Visible;

    public static Visibility MacOSIntegration { get; } = SulStrap.Utility.Platform.IsMacOS ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility VoidEdit { get; } =
        SulStrap.Integrations.VoidEditLauncher.IsAvailable ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility PortableImages { get; } =
        SulStrap.Utility.Platform.UsesPortableUi ? Visibility.Visible : Visibility.Collapsed;

    public static bool IsSupported(FeatureId feature)
    {
        return Resolve(feature) == Visibility.Visible;
    }

    private static Visibility Resolve(FeatureId feature)
    {
        if (SulStrap.Utility.Platform.IsWindows)
        {
            return Visibility.Visible;
        }

        try
        {
            IPlatformHost? host = SulStrap.Utility.Platform.RuntimeHost;
            return SulStrap.Core.PlatformFeatureGate.IsHidden(host?.Capabilities, feature) ? Visibility.Collapsed : Visibility.Visible;
        }
        catch
        {
            return Visibility.Collapsed;
        }
    }
}
