using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace SulStrap.Utility;

public static class ClipboardService
{
    public static Task<bool> SetTextAsync(string? text, CancellationToken cancellationToken = default)
    {
        string value = text ?? string.Empty;
        if (Platform.UsesLinuxHost)
            return Task.Run(() => SetText(value), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(SetText(value));
    }

    public static bool SetText(string? text)
    {
        string value = text ?? string.Empty;

        if (Platform.UsesLinuxHost)
        {
            if (SulStrap.Platform.Linux.LinuxClipboard.QueueSetText(value))
            {
                SulStrap.UI.LinuxClipboardBridge.Invalidate();
                return true;
            }

            App.Logger?.WriteLine("ClipboardService::SetText", "The system clipboard could not be updated by the Linux clipboard service");
            return false;
        }

        if (Platform.IsMacOS)
        {
            if (SulStrap.Platform.MacOS.MacOSClipboard.SetText(value))
            {
                SulStrap.UI.LinuxClipboardBridge.Invalidate();
                return true;
            }
            App.Logger?.WriteLine("ClipboardService::SetText", "The macOS pasteboard could not be updated");
            return false;
        }

        try
        {
            Clipboard.SetText(value);
            return true;
        }
        catch (Exception ex)
        {
            App.Logger?.WriteLine("ClipboardService::SetText", "The clipboard could not be updated: " + ex.Message);
            return false;
        }
    }

    public static bool SetDataObject(object? data, bool copy = true)
    {
        if (data is string text)
            return SetText(text);

        if (Platform.UsesPortableUi)
            return SetText(data?.ToString());

        try
        {
            Clipboard.SetDataObject(data!, copy);
            return true;
        }
        catch (Exception ex)
        {
            App.Logger?.WriteLine("ClipboardService::SetDataObject", "The clipboard could not be updated: " + ex.Message);
            return false;
        }
    }

    public static string GetText()
    {
        if (Platform.UsesLinuxHost)
        {
            string? native = SulStrap.Platform.Linux.LinuxClipboard.GetText();
            return native ?? string.Empty;
        }

        if (Platform.IsMacOS)
            return SulStrap.Platform.MacOS.MacOSClipboard.GetText() ?? string.Empty;

        try
        {
            return Clipboard.GetText() ?? string.Empty;
        }
        catch (Exception ex)
        {
            App.Logger?.WriteLine("ClipboardService::GetText", "The clipboard could not be read: " + ex.Message);
            return string.Empty;
        }
    }

    public static bool ContainsText()
    {
        if (Platform.UsesPortableUi)
            return GetText().Length > 0;

        try
        {
            return Clipboard.ContainsText();
        }
        catch (Exception)
        {
            return false;
        }
    }
}
