using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SulStrap.Integrations.AntiAliasing;
using SulStrap.Integrations.FrameGeneration;
using SulStrap.Platform.Linux;

namespace SulStrap.Utility;

internal static class LinuxEffectMapper
{
    public const int SupportedAntiAliasingMethods = 5;

    static LinuxEffectMapper()
    {
        if (Platform.UsesLinuxHost)
        {
            LinuxSoberRuntimeProvider.EffectLayersDisabled += OnEffectLayersDisabled;
            LinuxMocktailRuntimeProvider.EffectLayersDisabled += OnEffectLayersDisabled;
        }
    }

    private static void OnEffectLayersDisabled()
    {
        SulStrap.Integrations.Overlays.OverlayHub.SetLinuxHomepageNativeShaderActive(false);
    }

    public static LinuxEffectOptions CreateOptions()
    {
        int soberSharpness = Math.Clamp(App.Settings.Prop.SoberSharpness, 0, 100);
        bool soberSharpen = soberSharpness > 0;
        float sharpnessAmount = soberSharpen ? soberSharpness / 100f : 0.4f;

        LinuxHomepageShader.HomepageMedia? homepageMedia = LinuxHomepageShader.ResolveMedia();
        string? homepageShader = LinuxHomepageShader.Build(homepageMedia);

        IReadOnlyList<string> reshadeEffects = SulStrap.Integrations.RiShade.LinuxReShade.ShouldApply
            ? SulStrap.Integrations.RiShade.LinuxReShade.EnabledEffectPaths()
            : Array.Empty<string>();

        return new LinuxEffectOptions(
            Enabled: soberSharpen || MapAntiAliasing() is not null || MapFrameGenMultiplier() > 1 || homepageShader is not null || reshadeEffects.Count > 0,
            AntiAliasing: MapAntiAliasing(),
            AntiAliasingUltra: AntiAliasingSettings.MethodIndex is 2 or 4,
            Sharpening: soberSharpen,
            SharpnessAmount: sharpnessAmount,
            GradingShader: null,
            HomepageShader: homepageShader,
            HomepageMediaPath: homepageMedia?.Path,
            FrameGenMultiplier: MapFrameGenMultiplier(),
            ReShadeEffects: reshadeEffects,
            ReShadeShaderPath: SulStrap.Integrations.RiShade.LinuxReShade.ShaderDirectory,
            ReShadeTexturePath: SulStrap.Integrations.RiShade.LinuxReShade.TextureDirectory,
            DepthCapture: App.Settings.Prop.LinuxReShadeDepth,
            OverlayLayerDirectory: reshadeEffects.Count > 0 ? SulStrap.Integrations.RiShade.LinuxReShade.InstallOverlay() : null);
    }

    public static string? MapAntiAliasing()
    {
        return AntiAliasingSettings.MethodIndex switch
        {
            1 or 2 => "fxaa",
            3 or 4 => "smaa",
            _ => LinuxNvidiaSettings.Read().Fxaa ? "fxaa" : null
        };
    }

    private static int MapFrameGenMultiplier()
    {
        return FrameGenSettings.ModeIndex > 0 ? 2 : 0;
    }

    public static void RefreshConfiguration()
    {
        if (!SulStrap.Utility.Platform.UsesLinuxHost)
            return;

        try
        {
            SulStrap.Platform.Linux.LinuxEffectOptions options = CreateOptions();

            if (!options.Enabled)
                return;

            SulStrap.Platform.Linux.LinuxEffectLayers.WriteConfiguration(options);
        }
        catch (Exception ex)
        {
            App.Logger?.WriteLine("LinuxEffectMapper::RefreshConfiguration", "The effect configuration could not be refreshed: " + ex.Message);
        }
    }
}
