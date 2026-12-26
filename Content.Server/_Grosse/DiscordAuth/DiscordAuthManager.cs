using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Content.Shared._Grosse.CCVar;
using Content.Shared._Grosse.DiscordAuth;
using JetBrains.Annotations;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server._Grosse.DiscordAuth;

public sealed partial class DiscordAuthManager
{
    [Dependency] private IServerNetManager _netMgr = default!;
    [Dependency] private IPlayerManager _playerMgr = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    private ISawmill _sawmill = default!;
    private readonly HttpClient _httpClient = new();
    private readonly Dictionary<NetUserId, bool> _isLoggedIn = new();

    public bool IsEnabled { get; private set; }
    public bool IsOpt { get; private set; }

    private string _apiUrl = string.Empty;
    private string _apiKey = string.Empty;

    /// <summary>
    /// Raised when a player passed verification or the feature is disabled.
    /// </summary>
    public event EventHandler<ICommonSession>? PlayerVerified;

    public void Initialize()
    {
        _sawmill = Logger.GetSawmill("discord_auth");

        _cfg.OnValueChanged(CCVars.DiscordAuthEnabled, v => IsEnabled = v, true);
        _cfg.OnValueChanged(CCVars.DiscordAuthApiUrl, v => _apiUrl = v, true);
        _cfg.OnValueChanged(CCVars.DiscordAuthApiKey, v => _apiKey = v, true);
        _cfg.OnValueChanged(CCVars.DiscordAuthIsOptional, v => IsOpt = v, true);

        _netMgr.RegisterNetMessage<MsgDiscordAuthRequired>();
        _netMgr.RegisterNetMessage<MsgDiscordAuthPassed>();
        _netMgr.RegisterNetMessage<MsgDiscordAuthCheck>(OnAuthCheck);
        _netMgr.RegisterNetMessage<MsgDiscordAuthByPass>(OnByPass);

        _playerMgr.PlayerStatusChanged += OnPlayerStatusChanged;
    }

    private void OnByPass(MsgDiscordAuthByPass message)
    {
        if (!IsEnabled || !IsOpt)
            return;

        var session = _playerMgr.GetSessionById(message.MsgChannel.UserId);
        PlayerVerified?.Invoke(this, session);
        JoinGameIfNeeded(session);
    }

    private async void OnAuthCheck(MsgDiscordAuthCheck message)
    {
        var userId = message.MsgChannel.UserId;
        bool isVerified;
        try
        {
            isVerified = await IsVerified(userId);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Discord verification check failed for {userId}: {e}");
            return;
        }

        if (!isVerified)
            return;

        _isLoggedIn[userId] = true;
        var session = _playerMgr.GetSessionById(userId);
        session.Channel.SendMessage(new MsgDiscordAuthPassed());
        PlayerVerified?.Invoke(this, session);
        JoinGameIfNeeded(session);
    }

    private async void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs e)
    {
        if (e.NewStatus == SessionStatus.Disconnected)
        {
            _isLoggedIn.Remove(e.Session.UserId);
            return;
        }

        if (e.NewStatus != SessionStatus.Connected)
            return;

        if (!IsEnabled)
        {
            _isLoggedIn[e.Session.UserId] = true;
            PlayerVerified?.Invoke(this, e.Session);
            return;
        }

        bool isVerified;
        try
        {
            isVerified = await IsVerified(e.Session.UserId);
        }
        catch (Exception ex)
        {
            _sawmill.Error($"Discord verification failed for {e.Session.UserId}: {ex}");
            isVerified = false;
        }

        _isLoggedIn[e.Session.UserId] = isVerified;

        if (isVerified)
        {
            e.Session.Channel.SendMessage(new MsgDiscordAuthPassed());
            PlayerVerified?.Invoke(this, e.Session);
            JoinGameIfNeeded(e.Session);
            return;
        }

        try
        {
            var authUrl = await GenerateAuthLink(e.Session.UserId);
            var msg = new MsgDiscordAuthRequired { AuthUrl = authUrl.Url, QrCode = authUrl.Qrcode };
            e.Session.Channel.SendMessage(msg);
        }
        catch (Exception ex)
        {
            _sawmill.Error($"Failed to generate Discord auth link for {e.Session.UserId}: {ex}");
            e.Session.Channel.Disconnect("Discord auth is unavailable");
        }
    }

    public async Task<DiscordGenerateLinkResponse> GenerateAuthLink(NetUserId userId, CancellationToken cancel = default)
    {
        _sawmill.Info($"Player {userId} requested generation Discord verification link");

        var requestUrl = $"{_apiUrl}/{WebUtility.UrlEncode(userId.ToString())}?key={_apiKey}";
        var response = await _httpClient.PostAsync(requestUrl, null, cancel);
        if (!response.IsSuccessStatusCode)
        {
            var content = await response.Content.ReadAsStringAsync(cancel);
            throw new Exception($"Verification API returned bad status code: {response.StatusCode}\nResponse: {content}");
        }

        var data = await response.Content.ReadFromJsonAsync<DiscordGenerateLinkResponse>(cancellationToken: cancel);
        return data!;
    }

    public async Task<bool> IsVerified(NetUserId userId, CancellationToken cancel = default)
    {
        _sawmill.Debug($"Player {userId} check Discord verification");

        var requestUrl = $"{_apiUrl}/{WebUtility.UrlEncode(userId.ToString())}";
        var response = await _httpClient.GetAsync(requestUrl, cancel);
        if (!response.IsSuccessStatusCode)
        {
            var content = await response.Content.ReadAsStringAsync(cancel);
            throw new Exception($"Verification API returned bad status code: {response.StatusCode}\nResponse: {content}");
        }

        var data = await response.Content.ReadFromJsonAsync<DiscordAuthInfoResponse>(cancellationToken: cancel);
        return data!.IsLinked;
    }

    public bool IsCached(ICommonSession user)
    {
        if (!IsEnabled)
            return true;

        return _isLoggedIn.TryGetValue(user.UserId, out var isLoggedIn) && isLoggedIn;
    }

    private void JoinGameIfNeeded(ICommonSession session)
    {
        if (session.Status is SessionStatus.Connected)
            _playerMgr.JoinGame(session);
    }

    [UsedImplicitly]
    public sealed record DiscordGenerateLinkResponse(string Url, byte[] Qrcode);

    [UsedImplicitly]
    private sealed record DiscordAuthInfoResponse(bool IsLinked);
}
