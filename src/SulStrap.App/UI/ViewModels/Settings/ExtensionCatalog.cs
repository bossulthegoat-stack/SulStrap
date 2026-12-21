using System.Collections.Generic;

namespace SulStrap.UI.Elements.Settings.Pages;

public static class ExtensionCatalog
{
    public const string ReShadeIcon = "pack://application:,,,/Resources/ReShadeIcon.png";

    public const string RiShadeIcon = "https://raw.githubusercontent.com/KloBraticc/RiShade/main/Images/RiShde.png";

    public const string RojoIcon = "https://github.com/rojo-rbx.png";

    public const string SulStrapIcon = "pack://application:,,,/SulStrap.png";

    public static readonly string[] Categories =
    {
        ExtensionViewModel.TypeExtensions,
        ExtensionViewModel.TypeStudio,
    };

    private static readonly string[] DisplayOrder =
    {
        "rishade",
        "reshade",
        "swifttunnel",
        "studioreshade",
        "rojo",
        "studioplugin",
    };

    public static List<ExtensionEntry> Build(ExtensionViewModel vm)
    {
        var entries = new List<ExtensionEntry>
        {
            new ExtensionEntry("rishade", () => vm.rishadeenabler, value => vm.rishadeenabler = value)
            {
                Name = "RiShade",
                Author = "SulStrap",
                AuthorIcon = RiShadeIcon,
                Type = ExtensionViewModel.TypeExtensions,
                WorksWith = SulStrap.Utility.Platform.UsesLinuxHost ? ["Mocktail"] : ["Roblox Player"],
                Tags = ["Shaders", "Visuals", "Screenshots"],
                Summary = SulStrap.Utility.Platform.UsesLinuxHost
                    ? SulStrap.Resources.Strings.Ui_RiShade_Linux_Summary
                    : "Shaders and visual effects for Roblox.",
                Description = [],
                Icon = RiShadeIcon,
                CanOpen = App.RiShadeAvailable && !SulStrap.Utility.Platform.UsesLinuxHost,
                ComingSoon = !App.RiShadeAvailable,
                SearchText = "RiShade shaders sky weather visuals effects depth Vulkan Mocktail",
            },
            new ExtensionEntry("rojo", () => vm.rojoenabler, value => vm.rojoenabler = value)
            {
                Name = "Rojo",
                Author = "rojo-rbx",
                AuthorIcon = RojoIcon,
                Type = ExtensionViewModel.TypeStudio,
                WorksWith = ["Roblox Studio"],
                Tags = ["Sync", "Git", "Build"],
                Summary = "Syncs code files from your computer into Roblox Studio live.",
                Description =
                [
                    "Rojo lets you write Luau in your own editor and keeps Roblox Studio in sync as you save. Your project lives on disk, so you can use Git, code review and every other tool your editor has.",
                    "SulStrap installs the Rojo command line for you and adds project tools: create a project, start or stop syncing, build a place file and install the Studio plugin, all from this page.",
                ],
                Icon = RojoIcon,
                Source = "https://github.com/rojo-rbx/rojo",
                CanOpen = false,
                HasTools = true,
                SearchText = "Rojo filesystem sync studio project git version control serve build init plugin",
            },
            new ExtensionEntry("studioplugin", () => vm.studiopluginenabler, value => vm.studiopluginenabler = value)
            {
                Name = "SulStrap Studio plugin",
                Author = "SulStrap",
                AuthorIcon = SulStrapIcon,
                Type = ExtensionViewModel.TypeStudio,
                WorksWith = ["Roblox Studio"],
                Tags = ["Discord", "Rich presence", "Studio"],
                Summary = "A SulStrap panel in Studio. Shows what you are building on Discord.",
                Description =
                [
                    "Adds a SulStrap panel inside Roblox Studio and reports what you are working on to Discord rich presence: the place name, the script you have open and whether you are testing or building.",
                    "Nothing is uploaded anywhere. The plugin only talks to the SulStrap running on your PC.",
                ],
                Icon = SulStrapIcon,
                CanOpen = false,
                SearchText = "SulStrap Studio plugin panel Discord rich presence rpc place script",
            },
        };
        if (SulStrap.Utility.Platform.IsWindows)
            entries.Add(
                new ExtensionEntry("studioreshade", () => vm.studioreshadeenabler, value => vm.studioreshadeenabler = value)
                {
                    Name = "ReShade for Roblox Studio",
                    Author = "crosire",
                    AuthorIcon = ReShadeIcon,
                    Type = ExtensionViewModel.TypeStudio,
                    WorksWith = ["Roblox Studio"],
                    Tags = ["Shaders", "Visuals", "Studio"],
                    Summary =
                        "Runs ReShade inside Roblox Studio. Press Home in Studio to open it.",
                    Description =
                    [
                        "SulStrap places the official ReShade runtime next to Roblox Studio every time you open Studio through SulStrap, so shaders keep working after Studio updates.",
                        "Studio gives ReShade its real depth buffer, so depth effects like reflections and ambient occlusion are sharper than in the player.",
                        "If Studio already has its own ReShade, SulStrap leaves it alone, and turning this off removes only the copy SulStrap added.",
                    ],
                    Icon = ReShadeIcon,
                    CanOpen = false,
                    SearchText = "ReShade Roblox Studio shaders Bloxshade visuals effects presets depth",
                }
            );
        if (SulStrap.Utility.Platform.IsWindows)
            entries.Insert(
                1,
                new ExtensionEntry(
                    "swifttunnel",
                    () => vm.SwiftTunnelInstalled,
                    value => vm.SwiftTunnelInstalled = value,
                    () => vm.SwiftTunnelBusy
                )
                {
                    Name = "SwiftTunnel",
                    Author = "SwiftTunnel",
                    AuthorIcon = SulStrap.Utility.SwiftTunnel.Icon,
                    Icon = SulStrap.Utility.SwiftTunnel.Icon,
                    Type = ExtensionViewModel.TypeExtensions,
                    WorksWith = ["Roblox Player"],
                    Tags = [SulStrap.Utility.SwiftTunnel.Text("Network"), SulStrap.Utility.SwiftTunnel.Text("Routing"), "Windows"],
                    Summary = SulStrap.Utility.SwiftTunnel.Text("Summary"),
                    Description = [SulStrap.Utility.SwiftTunnel.Text("Description"), SulStrap.Utility.SwiftTunnel.Text("Setup")],
                    Source = "https://github.com/Swift-tunnel/swifttunnel-app",
                    CanOpen = true,
                    SearchText = "SwiftTunnel Swift Tunnel game network latency routing split tunneling Windows",
                }
            );
        if (SulStrap.Utility.Platform.UsesLinuxHost)
        {
            entries.Add(
                new ExtensionEntry("reshade", () => vm.linuxreshadeenabler, value => vm.linuxreshadeenabler = value)
                {
                    Name = "ReShade",
                    Author = "crosire",
                    AuthorIcon = ReShadeIcon,
                    Type = ExtensionViewModel.TypeExtensions,
                    WorksWith = ["Sober", "Mocktail"],
                    Tags = ["Shaders", "Visuals", "Depth"],
                    Summary = SulStrap.Resources.Strings.Ui_ReShade_Linux_Summary,
                    Description = [SulStrap.Resources.Strings.Ui_ReShade_Linux_Description, SulStrap.Resources.Strings.Ui_ReShade_Linux_Usage],
                    Icon = ReShadeIcon,
                    CanOpen = false,
                    Source = "https://github.com/crosire/reshade-shaders",
                    SearchText = "ReShade shaders effects depth vkBasalt Vulkan Sober Mocktail visuals presets",
                }
            );
            return entries
                .Where(entry => entry.Id is "rishade" or "reshade")
                .OrderBy(entry => Array.IndexOf(DisplayOrder, entry.Id))
                .ToList();
        }
        return entries.OrderBy(entry => Array.IndexOf(DisplayOrder, entry.Id) is int index && index >= 0 ? index : int.MaxValue).ToList();
    }
}
