import Foundation

// Preset FastFlags modelled on SulStrap's Android FlagPresets and FlagWriter.
// The keys and values match what the Android app writes, so exported profiles
// behave the same when imported into SulStrap on PC or Android.

struct FlagPreset: Identifiable {
    let id: String
    let name: String
    let subtitle: String
    let category: String
    let systemImage: String
    let flags: [String: FlagValue]
}

enum FlagCatalog {
    static let categoryOrder = ["Performance", "Graphics", "Quick setup", "World detail", "Interface", "Network"]

    static let presets: [FlagPreset] = [
        // MARK: Performance
        FlagPreset(
            id: "fps-120",
            name: "120 FPS cap",
            subtitle: "Smooth frame rate, turns off the game FPS cap and vsync",
            category: "Performance",
            systemImage: "speedometer",
            flags: fpsFlags(120)
        ),
        FlagPreset(
            id: "fps-144",
            name: "144 FPS cap",
            subtitle: "For 144 Hz screens",
            category: "Performance",
            systemImage: "speedometer",
            flags: fpsFlags(144)
        ),
        FlagPreset(
            id: "fps-240",
            name: "240 FPS cap",
            subtitle: "High refresh rate gaming",
            category: "Performance",
            systemImage: "gauge.with.dots.needle.67percent",
            flags: fpsFlags(240)
        ),
        FlagPreset(
            id: "fps-unlimited",
            name: "Unlimited FPS",
            subtitle: "Removes the 240 FPS cap as well. May add latency on some devices",
            category: "Performance",
            systemImage: "bolt.fill",
            flags: fpsFlags(9999)
        ),
        FlagPreset(
            id: "show-fps",
            name: "FPS counter",
            subtitle: "Shows the frame rate in the corner",
            category: "Performance",
            systemImage: "number",
            flags: ["FFlagDebugDisplayFPS": .bool(true)]
        ),

        // MARK: Graphics
        FlagPreset(
            id: "graphics-low",
            name: "Low-end performance",
            subtitle: "Lowest quality graphics, no grass, no shadows, no blur",
            category: "Graphics",
            systemImage: "tortoise.fill",
            flags: [
                "DFIntDebugFRMQualityLevelOverride": .int(1),
                "FIntDebugForceMSAASamples": .int(1),
                "DFFlagTextureQualityOverrideEnabled": .bool(true),
                "DFIntTextureQualityOverride": .int(0),
                "FIntFRMMinGrassDistance": .int(0),
                "FIntFRMMaxGrassDistance": .int(0),
                "DFFlagDebugPauseVoxelizer": .bool(true),
                "FIntRenderShadowmapBias": .int(-1),
                "FIntRobloxGuiBlurIntensity": .int(0)
            ]
        ),
        FlagPreset(
            id: "graphics-max",
            name: "Maximum graphics",
            subtitle: "Locks the highest graphics level with 4x anti-aliasing",
            category: "Graphics",
            systemImage: "sparkles",
            flags: [
                "DFIntDebugFRMQualityLevelOverride": .int(21),
                "FIntDebugForceMSAASamples": .int(4),
                "DFFlagTextureQualityOverrideEnabled": .bool(true),
                "DFIntTextureQualityOverride": .int(3)
            ]
        ),
        FlagPreset(
            id: "no-grass",
            name: "Remove grass",
            subtitle: "Hides the built-in terrain grass",
            category: "Graphics",
            systemImage: "leaf.fill",
            flags: [
                "FIntFRMMinGrassDistance": .int(0),
                "FIntFRMMaxGrassDistance": .int(0)
            ]
        ),
        FlagPreset(
            id: "still-grass",
            name: "Stop grass movement",
            subtitle: "Grass stays still instead of swaying",
            category: "Graphics",
            systemImage: "wind",
            flags: ["FIntGrassMovementReducedMotionFactor": .int(0)]
        ),
        FlagPreset(
            id: "no-shadows",
            name: "Disable shadows",
            subtitle: "Turns off Roblox shadows",
            category: "Graphics",
            systemImage: "sun.max.fill",
            flags: [
                "DFFlagDebugPauseVoxelizer": .bool(true),
                "FIntRenderShadowmapBias": .int(-1)
            ]
        ),
        FlagPreset(
            id: "no-blur",
            name: "Remove blur",
            subtitle: "Removes the interface blur effect",
            category: "Graphics",
            systemImage: "drop.fill",
            flags: ["FIntRobloxGuiBlurIntensity": .int(0)]
        ),
        FlagPreset(
            id: "gray-sky",
            name: "Gray sky",
            subtitle: "Replaces the sky with plain gray",
            category: "Graphics",
            systemImage: "cloud.fill",
            flags: ["FFlagDebugSkyGray": .bool(true)]
        ),
        FlagPreset(
            id: "remove-postfx",
            name: "Disable post-processing",
            subtitle: "Turns off post effects such as bloom and depth of field",
            category: "Graphics",
            systemImage: "camera.filters",
            flags: ["FFlagDisablePostFx": .bool(true)]
        ),

        // MARK: Quick setup
        FlagPreset(
            id: "quick-balanced",
            name: "Balanced, recommended",
            subtitle: "Medium textures and 2x anti-aliasing",
            category: "Quick setup",
            systemImage: "scale.3d",
            flags: [
                "DFFlagTextureQualityOverrideEnabled": .bool(true),
                "DFIntTextureQualityOverride": .int(2),
                "FIntDebugForceMSAASamples": .int(2)
            ]
        ),
        FlagPreset(
            id: "quick-performance",
            name: "Performance",
            subtitle: "Lowest textures and 1x anti-aliasing",
            category: "Quick setup",
            systemImage: "hare.fill",
            flags: [
                "DFFlagTextureQualityOverrideEnabled": .bool(true),
                "DFIntTextureQualityOverride": .int(0),
                "FIntDebugForceMSAASamples": .int(1)
            ]
        ),
        FlagPreset(
            id: "quick-quality",
            name: "Quality",
            subtitle: "High textures and 4x anti-aliasing",
            category: "Quick setup",
            systemImage: "rosette",
            flags: [
                "DFFlagTextureQualityOverrideEnabled": .bool(true),
                "DFIntTextureQualityOverride": .int(3),
                "FIntDebugForceMSAASamples": .int(4)
            ]
        ),

        // MARK: World detail
        FlagPreset(
            id: "mesh-high",
            name: "High mesh detail",
            subtitle: "Keeps distant objects detailed for longer",
            category: "World detail",
            systemImage: "cube.transparent.fill",
            flags: [
                "DFIntCSGLevelOfDetailSwitchingDistance": .int(3),
                "DFIntCSGLevelOfDetailSwitchingDistanceL12": .int(2),
                "DFIntCSGLevelOfDetailSwitchingDistanceL23": .int(1),
                "DFIntCSGLevelOfDetailSwitchingDistanceL34": .int(0)
            ]
        ),
        FlagPreset(
            id: "mesh-low",
            name: "Low mesh detail",
            subtitle: "Drops distant geometry detail sooner for better performance",
            category: "World detail",
            systemImage: "cube.fill",
            flags: [
                "DFIntCSGLevelOfDetailSwitchingDistance": .int(1),
                "DFIntCSGLevelOfDetailSwitchingDistanceL12": .int(0),
                "DFIntCSGLevelOfDetailSwitchingDistanceL23": .int(0),
                "DFIntCSGLevelOfDetailSwitchingDistanceL34": .int(0)
            ]
        ),

        // MARK: Interface
        FlagPreset(
            id: "gui-hide-group",
            name: "Enable GUI hide toggles",
            subtitle: "Lets you hide Roblox interface groups from the in-game menu",
            category: "Interface",
            systemImage: "eye.slash.fill",
            flags: [
                "DFIntCanHideGuiGroupId": .int(1),
                "FFlagUserShowGuiHideToggles": .bool(true)
            ]
        ),

        // MARK: Network
        FlagPreset(
            id: "less-lag-spikes",
            name: "Reduce lag spikes",
            subtitle: "Limits bandwidth manager catch-up bursts",
            category: "Network",
            systemImage: "waveform.path.ecg",
            flags: [
                "DFIntBandwidthManagerApplicationDefaultBps": .int(96000),
                "DFIntBandwidthManagerDataSenderMaxWorkCatchupMs": .int(50)
            ]
        ),
        FlagPreset(
            id: "fast-load",
            name: "Fast loading",
            subtitle: "Preloads more assets and shortens the image timeout",
            category: "Network",
            systemImage: "arrow.down.circle.fill",
            flags: [
                "DFIntNumAssetsMaxToPreload": .int(2147483647),
                "FStringGetPlayerImageDefaultTimeout": .string("1")
            ]
        ),
        FlagPreset(
            id: "mtu-1400",
            name: "MTU 1400",
            subtitle: "Smaller network packets can reduce packet loss on some connections",
            category: "Network",
            systemImage: "network",
            flags: ["DFIntConnectionMTUSize": .int(1400)]
        ),
        FlagPreset(
            id: "ping-breakdown",
            name: "Ping breakdown",
            subtitle: "Prints a data ping breakdown for debugging",
            category: "Network",
            systemImage: "antenna.radiowaves.left.and.right",
            flags: ["DFFlagDebugPrintDataPingBreakDown": .bool(true)]
        )
    ]

    static func presets(in category: String) -> [FlagPreset] {
        presets.filter { $0.category == category }
    }

    /// Mirrors FlagPresets.setFps on Android.
    static func fpsFlags(_ fps: Int) -> [String: FlagValue] {
        var flags: [String: FlagValue] = ["DFIntTaskSchedulerTargetFps": .int(fps)]
        if fps > 60 {
            flags["FFlagEnableAndroidVsync"] = .bool(false)
        }
        if fps > 240 {
            flags["FFlagTaskSchedulerLimitTargetFpsTo2402"] = .bool(false)
        }
        return flags
    }
}
