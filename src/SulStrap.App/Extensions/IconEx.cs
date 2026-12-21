using System;
using System.Drawing;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SulStrap.Enums;
using SulStrap.Resources;
using SulStrap.UI;

namespace SulStrap.Extensions;

public static class IconEx
{
    public static Icon GetSized(this Icon icon, int width, int height)
    {
        if (!SulStrap.Utility.Platform.IsWindows)
        {
            return icon;
        }
        return new Icon(icon, new Size(width, height));
    }

    public static ImageSource GetBootstrapperWindowIcon()
    {
        return GetIconSource(App.Settings.Prop.ActiveBootstrapperIcon);
    }

    internal static BitmapSource? LoadPortableIcon(BootstrapperIcon icon, int decodeWidth, string? customLocation = null)
    {
        if (icon == BootstrapperIcon.IconCustom)
        {
            string custom = customLocation ?? App.Settings.Prop.BootstrapperIconCustomLocation;
            if (!string.IsNullOrEmpty(custom) && File.Exists(custom))
            {
                try
                {
                    BitmapSource? loaded = UsesFrameDecoder(custom)
                        ? SulStrap.Utility.AnimatedIcon.LoadFirstFrame(custom, decodeWidth)
                        : SulStrap.Utility.SafeImaging.FromBytes(File.ReadAllBytes(custom), decodeWidth);
                    if (loaded != null)
                    {
                        return loaded;
                    }
                }
                catch (Exception ex)
                {
                    App.Logger?.WriteLine("IconEx::LoadPortableIcon", "Could not read the custom icon: " + ex.Message);
                }
            }
            icon = BootstrapperIcon.IconSulStrap;
        }

        if (icon == BootstrapperIcon.IconSulStrap)
        {
            BitmapSource? branded = SulStrap.Utility.Branding.LoadIcon(decodeWidth);
            if (branded != null)
            {
                return branded;
            }
        }

        string assembly = typeof(IconEx).Assembly.GetName().Name ?? "SulStrap";
        foreach (string candidate in new[]
        {
            "pack://application:,,,/Resources/" + icon + ".ico",
            "pack://application:,,,/" + assembly + ";component/Resources/" + icon + ".ico"
        })
        {
            BitmapSource? source = SulStrap.Utility.SafeImaging.FromUri(new Uri(candidate, UriKind.Absolute), decodeWidth);
            if (source != null)
            {
                return source;
            }
        }

        return null;
    }

    private static bool UsesFrameDecoder(string path) =>
        SulStrap.Utility.AnimatedIcon.IsAnimatable(path) || Path.GetExtension(path).Equals(".cur", StringComparison.OrdinalIgnoreCase);

    public static ImageSource GetIconSource(BootstrapperIcon icon, string? customLocation = null)
    {
        if (!SulStrap.Utility.Platform.IsWindows)
        {
            BitmapSource? portable = LoadPortableIcon(icon, 128, customLocation);
            if (portable != null)
            {
                return portable;
            }
        }

        if (icon == BootstrapperIcon.IconCustom)
        {
            string custom = customLocation ?? App.Settings.Prop.BootstrapperIconCustomLocation;
            if (!string.IsNullOrEmpty(custom) && File.Exists(custom) && UsesFrameDecoder(custom))
            {
                BitmapSource? frame = SulStrap.Utility.AnimatedIcon.LoadFirstFrame(custom, 128);
                if (frame != null)
                {
                    return frame;
                }
            }
            else if (!string.IsNullOrEmpty(custom) && File.Exists(custom))
            {
                ImageSource? loaded = DecodeIcon(() => File.OpenRead(custom));
                if (loaded != null)
                {
                    return loaded;
                }
                BitmapSource? fallback = SulStrap.Utility.SafeImaging.FromFile(custom, 128);
                if (fallback != null)
                {
                    return fallback;
                }
            }
            icon = BootstrapperIcon.IconSulStrap;
        }

        if (SulStrap.Utility.Platform.IsWindows)
        {
            try
            {
                return icon.GetIcon().GetImageSource();
            }
            catch (Exception ex)
            {
                App.Logger?.WriteLine("IconEx::GetIconSource", "System.Drawing fallback failed: " + ex.Message);
            }
        }

        Uri packUri = new("pack://application:,,,/SulStrap.png", UriKind.Absolute);
        if (!SulStrap.Utility.Platform.IsWindows)
        {
            ImageSource? decoded = DecodeIcon(() => System.Windows.Application.GetResourceStream(packUri)?.Stream);
            if (decoded != null)
            {
                return decoded;
            }
        }

        return SulStrap.Utility.SafeImaging.FromUri(packUri)!;
    }

    private static ImageSource? DecodeIcon(Func<Stream?> open)
    {
        try
        {
            using Stream? stream = open();
            if (stream == null)
            {
                return null;
            }
            using MemoryStream buffer = new MemoryStream();
            stream.CopyTo(buffer);
            buffer.Position = 0L;
            ImageSource source = GetLargestFrame(buffer);
            source.Freeze();
            return source;
        }
        catch
        {
            return null;
        }
    }

    public static ImageSource GetImageSource(this Icon icon, bool handleException = true)
    {
        using MemoryStream memoryStream = new MemoryStream();
        icon.Save(memoryStream);
        memoryStream.Position = 0L;
        if (handleException)
        {
            try
            {
                return GetLargestFrame(memoryStream);
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("IconEx::GetImageSource", ex);
                Frontend.ShowMessageBox(string.Format(Strings.Dialog_IconLoadFailed, ex.Message));
                return BootstrapperIcon.IconSulStrap.GetIcon().GetImageSource(handleException: false);
            }
        }
        return GetLargestFrame(memoryStream);
    }

    private static BitmapFrame GetLargestFrame(MemoryStream stream)
    {
        BitmapDecoder decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        BitmapFrame best = decoder.Frames[0];
        foreach (BitmapFrame frame in decoder.Frames)
        {
            if (frame.PixelWidth > best.PixelWidth)
            {
                best = frame;
            }
        }
        return best;
    }
}
