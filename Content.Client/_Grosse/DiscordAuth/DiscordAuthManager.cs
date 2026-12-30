using System.IO;
using Content.Shared._Grosse.CCVar;
using Content.Shared._Grosse.DiscordAuth;
using Robust.Client.Graphics;
using Robust.Client.State;
using Robust.Shared.Configuration;
using Robust.Shared.Network;

namespace Content.Client._Grosse.DiscordAuth;

public sealed partial class DiscordAuthManager
{
    [Dependency] private IClientNetManager _netManager = default!;
    [Dependency] private IStateManager _stateManager = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    public string AuthUrl { get; private set; } = string.Empty;
    public Texture? Qrcode { get; private set; }
    public bool IsVerified { get; private set; } = true;
    public bool IsOpt { get; private set; }
    public bool IsEnabled { get; private set; }

    public void Initialize()
    {
        _netManager.RegisterNetMessage<MsgDiscordAuthCheck>();
        _netManager.RegisterNetMessage<MsgDiscordAuthByPass>();
        _netManager.RegisterNetMessage<MsgDiscordAuthRequired>(OnDiscordAuthRequired);
        _netManager.RegisterNetMessage<MsgDiscordAuthPassed>(OnDiscordAuthPassed);

        _cfg.OnValueChanged(CCVars.DiscordAuthIsOptional, v => IsOpt = v, true);
        _cfg.OnValueChanged(CCVars.DiscordAuthEnabled, v => IsEnabled = v, true);
    }

    private void OnDiscordAuthRequired(MsgDiscordAuthRequired message)
    {
        IsVerified = false;
        AuthUrl = message.AuthUrl;
        Qrcode = null;
        if (message.QrCode.Length > 0)
        {
            using var ms = new MemoryStream(message.QrCode);
            Qrcode = Texture.LoadFromPNGStream(ms);
        }

        if (_stateManager.CurrentState is not DiscordAuthState)
            _stateManager.RequestStateChange<DiscordAuthState>();
    }

    private void OnDiscordAuthPassed(MsgDiscordAuthPassed message)
    {
        IsVerified = true;
    }

    public void ByPass()
    {
        IsVerified = false;
        _netManager.ClientSendMessage(new MsgDiscordAuthByPass());
    }
}
