using System;
using System.Windows;
using System.Windows.Threading;

namespace SulStrap.UI;

internal static class LinuxHiddenWindow
{
    private const int MaxAttempts = 24;

    private static readonly TimeSpan RetryInterval = TimeSpan.FromMilliseconds(250.0);

    public static void Hide(string title)
    {
        if (!SulStrap.Utility.Platform.UsesLinuxHost || string.IsNullOrWhiteSpace(title) || TryHide(null, title))
        {
            return;
        }

        Watch(null, title, keepChecking: false);
    }

    public static void Hide(Window window, string title)
    {
        if (!SulStrap.Utility.Platform.UsesLinuxHost || window is null)
        {
            return;
        }

        _ = TryHide(window, title);
        Watch(window, title, keepChecking: true);
    }

    private static void Watch(Window? window, string title, bool keepChecking)
    {
        new HideWatcher(window, title, keepChecking).Start();
    }

    private sealed class HideWatcher
    {
        private readonly Window? _window;

        private readonly string _title;

        private readonly bool _keepChecking;

        private readonly DispatcherTimer _timer;

        private int _attempts;

        public HideWatcher(Window? window, string title, bool keepChecking)
        {
            _window = window;
            _title = title;
            _keepChecking = keepChecking;
            _timer = new DispatcherTimer { Interval = RetryInterval };
        }

        public void Start()
        {
            if (_window is not null)
                _window.Closed += OnClosed;
            _timer.Tick += OnTick;
            _timer.Start();
        }

        private void Stop()
        {
            _timer.Stop();
            _timer.Tick -= OnTick;
            if (_window is not null)
                _window.Closed -= OnClosed;
        }

        private void OnClosed(object? sender, EventArgs e)
        {
            Stop();
        }

        private void OnTick(object? sender, EventArgs e)
        {
            _attempts++;
            bool hidden = TryHide(_window, _title);
            if ((!_keepChecking && hidden) || _attempts >= MaxAttempts)
                Stop();
        }
    }

    private static bool TryHide(Window? window, string title)
    {
        try
        {
            nint handle = window is null ? 0 : LinuxWindowMode.ResolveExactNativeWindow(window);
            if (handle == 0 && !string.IsNullOrWhiteSpace(title))
                handle = SulStrap.Platform.Linux.LinuxWindowInterop.FindOwnWindowByTitle(title);

            if (handle == 0)
                return false;

            if (!SulStrap.Platform.Linux.LinuxWindowInterop.IsOverrideRedirectWindow(handle))
            {
                if (!SulStrap.Platform.Linux.LinuxWindowInterop.TryPrepareUnmappedOverlayWindow(handle))
                    SulStrap.Platform.Linux.LinuxWindowInterop.TryPrepareOverlayWindow(handle);
            }

            SulStrap.Platform.Linux.LinuxWindowInterop.TrySetHiddenFromShell(handle);
            bool invisible = SulStrap.Platform.Linux.LinuxWindowInterop.TrySetInvisible(handle);
            if (window is null || !window.IsVisible)
                SulStrap.Platform.Linux.LinuxWindowInterop.TryWithdrawWindow(handle);
            return invisible;
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine("LinuxHiddenWindow::TryHide", "The window could not be hidden: " + ex.Message);
            return true;
        }
    }
}
