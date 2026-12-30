using System.Collections.Immutable;
using Content.Server._Grosse.DiscordAuth;
using Content.Server.GameTicking.Events;
using Content.Server.Station.Events;
using Content.Shared._Grosse.CCVar;
using Content.Shared.Roles;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Grosse.Players;

public sealed partial class DiscordJobWhitelist : EntitySystem
{
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private DiscordAuthManager _manager = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    private ImmutableArray<ProtoId<JobPrototype>> _whitelistedJobs = [];
    private ImmutableArray<ProtoId<AntagPrototype>> _whitelistedAntags = [];

    public override void Initialize()
    {
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
        SubscribeLocalEvent<StationJobsGetCandidatesEvent>(OnStationJobsGetCandidates);
        SubscribeLocalEvent<IsRoleAllowedEvent>(OnIsJobAllowed);
        SubscribeLocalEvent<GetDisallowedJobsEvent>(OnGetDisallowedJobs);

        CacheRoles();
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs ev)
    {
        if (ev.WasModified<JobPrototype>() || ev.WasModified<AntagPrototype>())
            CacheRoles();
    }

    private void OnStationJobsGetCandidates(ref StationJobsGetCandidatesEvent ev)
    {
        if (!_config.GetCVar(CCVars.DiscordAuthEnabled))
            return;

        for (var i = ev.Jobs.Count - 1; i >= 0; i--)
        {
            var job = ev.Jobs[i];
            if (_whitelistedJobs.Contains(job) &&
                _player.TryGetSessionById(ev.Player, out var player) &&
                !_manager.IsCached(player))
            {
                ev.Jobs.RemoveSwap(i);
            }
        }
    }

    private void OnIsJobAllowed(ref IsRoleAllowedEvent ev)
    {
        if (!_config.GetCVar(CCVars.DiscordAuthEnabled))
            return;

        if (ev.Jobs is not null)
        {
            foreach (var proto in ev.Jobs)
            {
                if (_whitelistedJobs.Contains(proto) && !_manager.IsCached(ev.Player))
                    ev.Cancelled = true;
            }
        }

        if (ev.Antags is not null)
        {
            foreach (var proto in ev.Antags)
            {
                if (_whitelistedAntags.Contains(proto) && !_manager.IsCached(ev.Player))
                    ev.Cancelled = true;
            }
        }
    }

    private void OnGetDisallowedJobs(ref GetDisallowedJobsEvent ev)
    {
        if (!_config.GetCVar(CCVars.DiscordAuthEnabled))
            return;

        if (_manager.IsCached(ev.Player))
            return;

        foreach (var job in _whitelistedJobs)
        {
            ev.Jobs.Add(job);
        }
    }

    private void CacheRoles()
    {
        var jobs = ImmutableArray.CreateBuilder<ProtoId<JobPrototype>>();
        foreach (var job in _prototypes.EnumeratePrototypes<JobPrototype>())
        {
            if (job.DiscordRequired)
                jobs.Add(job.ID);
        }

        var antags = ImmutableArray.CreateBuilder<ProtoId<AntagPrototype>>();
        foreach (var antag in _prototypes.EnumeratePrototypes<AntagPrototype>())
        {
            if (antag.DiscordRequired)
                antags.Add(antag.ID);
        }

        _whitelistedJobs = jobs.ToImmutable();
        _whitelistedAntags = antags.ToImmutable();
    }
}
