using System.Net.Http;
using System.Windows;
using System.Windows.Threading;
using DiscordRPC;
using DiscordRPC.Logging;
using DiscordRPC.Message;
using SulStrap.UI;

namespace SulStrap.Integrations;

internal static class SulStrapDiscordStatus
{
    private const string ApplicationId = "1459679943498661910";

    private const string LogIdent = "DiscordRPC";

    private static readonly DateTime SessionStart = DateTime.UtcNow;

    private static Dispatcher? _dispatcher;

    private static CancellationTokenSource? _lifetime;

    private static bool _installed;

    private static bool _started;

    private static bool _enabled;

    private static DiscordRpcClient? _client;

    private static object? _confirmedClient;

    private static bool _ready;

    private static DateTime _retryAtUtc;

    private static bool _failureLogged;

    private static bool _clearedLogged;

    private static DateTime _lastUpdate = DateTime.MinValue;

    private static bool _suppressed;

    private static string? _lastDetails;

    private static string? _lastExtra;

    private static DateTime _lastRobloxCheck = DateTime.MinValue;

    private static volatile bool _robloxRunning;

    private static int _robloxCheckRunning;

    private static string _avatarUrl = "";

    private static string _avatarText = "";

    private static bool _avatarLoading;

    public static void Install()
    {
        if (_installed)
            return;
        _installed = true;
        WindowActivity.Changed += WindowActivity_Changed;
    }

    private static void WindowActivity_Changed(object? sender, EventArgs e)
    {
        if (!_started)
        {
            if (sender is not Window window)
                return;
            Start(window.Dispatcher);
            return;
        }
        Refresh(true);
    }

    private static void Start(Dispatcher dispatcher)
    {
        if (_started || dispatcher.HasShutdownStarted)
            return;
        _started = true;
        _dispatcher = dispatcher;
        _enabled = App.Settings.Prop.VoidRPC;
        _lifetime = new CancellationTokenSource();
        dispatcher.ShutdownStarted += Dispatcher_ShutdownStarted;
        _ = SuperviseAsync(_lifetime.Token);
        _ = FetchAvatarAsync(_lifetime.Token);
    }

    private static void Dispatcher_ShutdownStarted(object? sender, EventArgs e)
    {
        if (_dispatcher != null)
            _dispatcher.ShutdownStarted -= Dispatcher_ShutdownStarted;
        WindowActivity.Changed -= WindowActivity_Changed;
        _lifetime?.Cancel();
        _lifetime?.Dispose();
        _lifetime = null;
        Release();
    }

    public static void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        if (_client == null)
            return;
        if (!enabled)
        {
            _client.ClearPresence();
            _lastDetails = null;
            _lastExtra = null;
            App.Logger.WriteLine(LogIdent, "DiscordRPC disabled.");
            return;
        }
        Refresh(true);
        App.Logger.WriteLine(LogIdent, "DiscordRPC enabled.");
    }

    public static void Refresh(bool force = false)
    {
        if (force)
            _lastUpdate = DateTime.MinValue;
        Update();
    }

    private static async Task SuperviseAsync(CancellationToken token)
    {
        Dispatcher? dispatcher = _dispatcher;
        if (dispatcher == null)
            return;
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (_enabled && _client == null && DateTime.UtcNow >= _retryAtUtc && DiscordIpc.TryFindPipe(out int pipe))
                    await dispatcher.InvokeAsync(() => CreateClient(pipe), DispatcherPriority.Background, token);

                if (_enabled && _ready)
                    await dispatcher.InvokeAsync(Update, DispatcherPriority.Background, token);

                await Task.Delay(DiscordIpc.PollInterval, token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (TaskCanceledException) { }
    }

    private static void CreateClient(int pipe)
    {
        if (_lifetime == null || !_enabled || _client != null)
            return;

        DiscordRpcLogger logger = new DiscordRpcLogger("DiscordRichPresence::App") { Level = LogLevel.Warning };
        DiscordRpcClient client = DiscordIpc.CreateClient(
            ApplicationId,
            pipe,
            static () => SulStrap.Utility.Branding.Name + " " + SulStrapPresence.PlatformName,
            logger
        );
        client.OnReady += Client_OnReady;
        client.OnError += Client_OnError;
        client.OnConnectionFailed += Client_OnConnectionFailed;
        client.OnClose += Client_OnClose;
        client.OnPresenceUpdate += Client_OnPresenceUpdate;
        _client = client;
        try
        {
            client.Initialize();
        }
        catch
        {
            LogDisconnectOnce();
            Release();
        }
    }

    private static void Post(Action action)
    {
        Dispatcher? dispatcher = _dispatcher;
        if (dispatcher != null && !dispatcher.HasShutdownStarted)
            dispatcher.BeginInvoke(action);
    }

    private static void Client_OnConnectionFailed(object sender, ConnectionFailedMessage e) => Post(() => RetryLater(sender));

    private static void Client_OnClose(object sender, CloseMessage e) => Post(() => RetryLater(sender));

    private static void Client_OnError(object sender, ErrorMessage e)
    {
        App.Logger.WriteLine(LogIdent, "DiscordRPC Error: " + e.Message);
    }

    private static void Client_OnPresenceUpdate(object sender, PresenceMessage e)
    {
        if (!ReferenceEquals(sender, _client) || ReferenceEquals(sender, _confirmedClient))
            return;
        _confirmedClient = sender;
        _failureLogged = false;
        _clearedLogged = false;
        App.Logger.WriteLine(LogIdent, "Discord confirmed the SulStrap activity");
    }

    private static void Client_OnReady(object sender, ReadyMessage e) => Post(() => OnReady(sender));

    private static void OnReady(object sender)
    {
        if (_lifetime == null || !ReferenceEquals(sender, _client))
            return;
        _ready = true;
        _failureLogged = false;
        _clearedLogged = false;
        _lastDetails = null;
        _lastExtra = null;
        _lastUpdate = DateTime.MinValue;
        _suppressed = false;
        App.Logger.WriteLine(LogIdent, "Discord RPC is ready for " + SulStrap.Utility.Branding.Name + " " + SulStrapPresence.PlatformName);
        Update();
    }

    private static void RetryLater(object client)
    {
        if (!ReferenceEquals(client, _client))
            return;
        LogDisconnectOnce();
        _retryAtUtc = DateTime.UtcNow + DiscordIpc.RetryDelay;
        Release();
    }

    private static void LogDisconnectOnce()
    {
        if (_failureLogged)
            return;
        _failureLogged = true;
        _clearedLogged = false;
        App.Logger.WriteLine(LogIdent, "Discord connection failed, retrying in " + (int)DiscordIpc.RetryDelay.TotalSeconds + " seconds");
    }

    private static void Release()
    {
        DiscordRpcClient? client = _client;
        _client = null;
        _ready = false;
        if (client == null)
            return;

        client.OnReady -= Client_OnReady;
        client.OnError -= Client_OnError;
        client.OnConnectionFailed -= Client_OnConnectionFailed;
        client.OnClose -= Client_OnClose;
        client.OnPresenceUpdate -= Client_OnPresenceUpdate;
        DiscordIpc.Close(client);
        if (!_clearedLogged)
        {
            _clearedLogged = true;
            App.Logger.WriteLine(LogIdent, "Cleared the SulStrap status and closed the connection");
        }
    }

    private static bool IsRobloxRunning()
    {
        if (_lastRobloxCheck == DateTime.MinValue && Interlocked.Exchange(ref _robloxCheckRunning, 1) == 0)
        {
            _lastRobloxCheck = DateTime.UtcNow;
            RefreshRobloxRunning();
            return _robloxRunning;
        }
        if ((DateTime.UtcNow - _lastRobloxCheck).TotalMilliseconds >= 1000.0 && Interlocked.Exchange(ref _robloxCheckRunning, 1) == 0)
        {
            _lastRobloxCheck = DateTime.UtcNow;
            _ = Task.Run(RefreshRobloxRunning);
        }
        return _robloxRunning;
    }

    private static void RefreshRobloxRunning()
    {
        try
        {
            _robloxRunning = SulStrap.Utility.Platform.UsesLinuxHost
                ? (
                    SulStrap.Platform.Linux.LinuxMocktailRuntimeProvider.IsMocktailRunningNow()
                    || SulStrap.Platform.Linux.LinuxSoberProcessProbe.IsRunningNow()
                )
                : (
                    SulStrap.Utility.Platform.IsMacOS
                        ? SulStrap.Utility.MacRobloxProcesses.IsGameRunning()
                        : SulStrap.Utility.ProcessScan.Any(SulStrap.Utility.Platform.RobloxPlayerProcessName)
                ) || SulStrap.Utility.ProcessScan.Any(SulStrap.Utility.Platform.RobloxStudioProcessName);
        }
        catch
        {
            _robloxRunning = false;
        }
        finally
        {
            Interlocked.Exchange(ref _robloxCheckRunning, 0);
        }
    }

    private static (string Details, SulStrapPresenceContext? Context) Describe(Window? window)
    {
        if (window is SulStrap.UI.Elements.Settings.MainWindow main)
            return main.GetDiscordStatus();
        if (window is SulStrap.UI.Elements.Dialogs.LaunchMenuDialog)
            return (SulStrap.Utility.RpcText.Mark("Launch Menu"), null);
        string title = (window?.Title ?? "").Trim();
        return (title.Length >= 2 ? title : SulStrap.Utility.RpcText.Mark("Idle"), null);
    }

    private static Window? FallbackWindow()
    {
        Window? last = WindowActivity.Last;
        if (last != null)
            return last;
        if (Application.Current == null)
            return null;
        foreach (Window window in Application.Current.Windows)
        {
            if (window is SulStrap.UI.Elements.Settings.MainWindow && window.IsVisible)
                return window;
        }
        return null;
    }

    private static void Update()
    {
        DiscordRpcClient? client = _client;
        if (client == null || !_ready || !_enabled || !DiscordIpc.IsReady(client))
            return;
        if (IsRobloxRunning())
        {
            if (!_suppressed)
            {
                try
                {
                    client.ClearPresence();
                }
                catch { }
                _suppressed = true;
                App.Logger.WriteLine(LogIdent, "Roblox is running, hid the SulStrap status so the game status shows");
                _lastDetails = null;
                _lastExtra = null;
            }
            return;
        }
        _suppressed = false;
        if ((DateTime.UtcNow - _lastUpdate).TotalMilliseconds < 1500.0)
            return;
        _lastUpdate = DateTime.UtcNow;

        string details;
        SulStrapPresenceContext? context = null;
        if (WindowActivity.IdleFor.TotalMilliseconds >= App.PresenceIdleMs)
            details = SulStrap.Utility.RpcText.Mark("Idle");
        else
            (details, context) = Describe(WindowActivity.Active ?? FallbackWindow());

        details = DiscordPresenceGuard.Text(details);
        if (details.Length < 2)
            details = SulStrap.Utility.Branding.Name;
        string imageUrl = context != null && SulStrapPresence.IsWebUrl(context.ImageUrl) ? DiscordPresenceGuard.Key(context.ImageUrl) : "";
        string buttonUrl = context != null && SulStrapPresence.IsWebUrl(context.ButtonUrl) ? context.ButtonUrl : "";
        string extra = imageUrl + "|" + buttonUrl + "|" + SulStrap.Utility.Branding.Name + "|" + SulStrap.Utility.RpcText.Render(details);
        if (details == _lastDetails && extra == _lastExtra)
            return;

        string version;
        try
        {
            version = App.Version ?? "";
        }
        catch
        {
            version = "";
        }
        string versionText = string.IsNullOrWhiteSpace(version) ? SulStrap.Utility.Branding.Name : SulStrap.Utility.Branding.Name + " v" + version;
        string logo = SulStrap.Utility.Branding.RpcLogoUrl;
        try
        {
            Assets assets =
                imageUrl.Length > 0
                    ? new Assets
                    {
                        LargeImageKey = imageUrl,
                        LargeImageText = DiscordPresenceGuard.Text(context!.ImageText.Length > 0 ? context.ImageText : details),
                        SmallImageKey = logo,
                        SmallImageText = versionText,
                    }
                    : new Assets
                    {
                        LargeImageKey = logo,
                        LargeImageText = versionText,
                        SmallImageKey = _avatarUrl.Length == 0 && _avatarLoading ? App.RpcLoadingImageUrl : DiscordPresenceGuard.Key(_avatarUrl),
                        SmallImageText = string.IsNullOrEmpty(_avatarUrl)
                            ? string.Empty
                            : DiscordPresenceGuard.Text(_avatarText.Length > 0 ? _avatarText : "Roblox"),
                    };
            DiscordRPC.Button getButton = new DiscordRPC.Button
            {
                Label = SulStrap.Utility.RpcText.Mark("Get") + " " + SulStrap.Utility.Branding.Name,
                Url = App.ProjectDownloadLink,
            };
            DiscordRPC.Button[] buttons =
                buttonUrl.Length > 0
                    ? [new DiscordRPC.Button { Label = DiscordPresenceGuard.Label(context!.ButtonLabel, "Open"), Url = buttonUrl }, getButton]
                    : [getButton, new DiscordRPC.Button { Label = "Join the Discord", Url = "https://discord.gg/bzdbHHytFR" }];
            if (
                !client.SetPresenceSafe(
                    new DiscordRPC.RichPresence
                    {
                        Details = details,
                        State = null,
                        StatusDisplay = StatusDisplayType.Name,
                        Timestamps = new Timestamps(SessionStart),
                        Assets = assets,
                        Buttons = buttons,
                    }
                )
            )
                return;
            _lastDetails = details;
            _lastExtra = extra;
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine(LogIdent, "SetPresence failed: " + ex.Message);
        }
    }

    private static void RefreshAvatar()
    {
        _lastDetails = null;
        _lastExtra = null;
        Refresh(true);
    }

    private static async Task FetchAvatarAsync(CancellationToken token)
    {
        Dispatcher? dispatcher = _dispatcher;
        if (dispatcher == null)
            return;
        try
        {
            string? cookie = RobloxCookie.Get();
            if (string.IsNullOrEmpty(cookie))
                return;
            _avatarLoading = true;
            await dispatcher.InvokeAsync(RefreshAvatar);
            long robloxId = 0;
            string userName = "";
            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (var request = new HttpRequestMessage(HttpMethod.Get, "https://users.roblox.com/v1/users/authenticated"))
            {
                cts.CancelAfter(TimeSpan.FromSeconds(15));
                request.Headers.TryAddWithoutValidation("Cookie", ".ROBLOSECURITY=" + cookie);
                using var response = await App.HttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                    return;
                string text = await SulStrap.Utility.Http.ReadStringBoundedAsync(response.Content, 200000, cts.Token).ConfigureAwait(false);
                using var doc = JsonDocument.Parse(text);
                if (doc.RootElement.TryGetProperty("id", out var idProp) && idProp.ValueKind == JsonValueKind.Number)
                    idProp.TryGetInt64(out robloxId);
                if (doc.RootElement.TryGetProperty("displayName", out var dn) && dn.ValueKind == JsonValueKind.String)
                    userName = dn.GetString() ?? "";
                if (string.IsNullOrEmpty(userName) && doc.RootElement.TryGetProperty("name", out var nm) && nm.ValueKind == JsonValueKind.String)
                    userName = nm.GetString() ?? "";
            }
            if (robloxId <= 0)
                return;
            string imageUrl = "";
            using (var cts2 = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                cts2.CancelAfter(TimeSpan.FromSeconds(15));
                using var thumbResponse = await App
                    .HttpClient.GetAsync(
                        "https://thumbnails.roblox.com/v1/users/avatar-headshot?userIds=" + robloxId + "&size=150x150&format=Png&isCircular=true",
                        HttpCompletionOption.ResponseHeadersRead,
                        cts2.Token
                    )
                    .ConfigureAwait(false);
                if (!thumbResponse.IsSuccessStatusCode)
                    return;
                string thumbText = await SulStrap.Utility.Http.ReadStringBoundedAsync(thumbResponse.Content, 200000, cts2.Token).ConfigureAwait(false);
                using var thumbDoc = JsonDocument.Parse(thumbText);
                if (
                    thumbDoc.RootElement.TryGetProperty("data", out var dataProp)
                    && dataProp.ValueKind == JsonValueKind.Array
                    && dataProp.GetArrayLength() > 0
                    && dataProp[0].TryGetProperty("imageUrl", out var urlProp)
                    && urlProp.ValueKind == JsonValueKind.String
                )
                    imageUrl = urlProp.GetString() ?? "";
            }
            if (string.IsNullOrEmpty(imageUrl) || imageUrl.Length > 250)
                return;
            if (!Uri.TryCreate(imageUrl, UriKind.Absolute, out Uri? imageUri) || imageUri.Scheme != Uri.UriSchemeHttps)
                return;
            string host = imageUri.Host.ToLowerInvariant();
            if (host != "tr.rbxcdn.com" && !host.EndsWith(".rbxcdn.com", StringComparison.Ordinal) && !host.EndsWith(".roblox.com", StringComparison.Ordinal))
                return;
            _avatarUrl = imageUri.AbsoluteUri;
            if (!string.IsNullOrEmpty(userName))
                _avatarText = userName;
            _avatarLoading = false;
            await dispatcher.InvokeAsync(RefreshAvatar);
        }
        catch (Exception ex)
        {
            App.Logger.WriteLine(LogIdent, "Avatar fetch failed: " + ex.GetType().Name);
        }
        finally
        {
            if (_avatarLoading)
            {
                _avatarLoading = false;
                if (!token.IsCancellationRequested && !dispatcher.HasShutdownStarted)
                {
                    try
                    {
                        await dispatcher.InvokeAsync(RefreshAvatar);
                    }
                    catch { }
                }
            }
        }
    }
}
