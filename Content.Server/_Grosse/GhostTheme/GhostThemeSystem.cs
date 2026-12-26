using Content.Corvax.Interfaces.Shared;
using Content.Shared._Grosse.CCVar;
using Content.Shared._Grosse.GhostTheme;
using Content.Shared.Ghost;
using Robust.Server.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;

#pragma warning disable CS0618 // Type or member is obsolete

namespace Content.Server._Grosse.GhostTheme;

public sealed partial class GhostThemeSystem : EntitySystem
{
    [Dependency] private ISharedSponsorsManager _sponsorsMgr = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private ISerializationManager _serialization = default!;
    [Dependency] private IServerNetConfigurationManager _netConfigManager = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PlayerAttachedEvent>(OnPlayerAttached);
    }

    private void OnPlayerAttached(PlayerAttachedEvent args)
    {
        var uid = args.Entity;
        if (!HasComp<GhostComponent>(uid))
            return;

        var prefGhost = _netConfigManager.GetClientCVar(args.Player.Channel, CCVars.SponsorsSelectedGhost);
#if DEBUG
        if (!_sponsorsMgr.TryGetServerPrototypes(args.Player.UserId, out var items))
        {
            items = new List<string>();
            foreach (var ghostProto in _prototypeManager.EnumeratePrototypes<GhostThemePrototype>())
            {
                items.Add(ghostProto.ID);
            }
        }

        if (!items.Contains(prefGhost))
            prefGhost = "";
#else
        if (!_sponsorsMgr.TryGetServerPrototypes(args.Player.UserId, out var items) || !items.Contains(prefGhost))
            prefGhost = "";
#endif

        GhostThemePrototype? ghostThemePrototype = null;
        if (string.IsNullOrEmpty(prefGhost) || !_prototypeManager.TryIndex(prefGhost, out ghostThemePrototype))
        {
            if (!_sponsorsMgr.TryGetGhostTheme(args.Player.UserId, out var ghostTheme) ||
                !_prototypeManager.TryIndex(ghostTheme, out ghostThemePrototype))
            {
                return;
            }
        }

        foreach (var entry in ghostThemePrototype.Components.Values)
        {
            var comp = (Component) _serialization.CreateCopy(entry.Component, notNullableOverride: true);
            AddComp(uid, comp, true);
        }

        EnsureComp<GhostThemeComponent>(uid).GhostTheme = ghostThemePrototype.ID;
    }
}
