using Content.Server.Chat.Systems;
using Content.Server.NPC.Components;
using Content.Server.NPC.Systems;
using Content.Shared.Chat;
using Content.Shared.CombatMode;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.NPC.Systems;
using Robust.Shared.Map;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Grosse.Npc;

public sealed partial class NpcPackRetaliationSystem : EntitySystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private NpcFactionSystem _factions = default!;
    [Dependency] private NPCRetaliationSystem _retaliation = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly Dictionary<(string Group, MapId Map), TimeSpan> _nextLine = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<NpcPackRetaliationComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<NpcPackRetaliationComponent, DisarmedEvent>(OnDisarmed);
    }

    private void OnDamageChanged(Entity<NpcPackRetaliationComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || args.Origin is not { } origin)
            return;

        AggroPack(ent, origin);
    }

    private void OnDisarmed(Entity<NpcPackRetaliationComponent> ent, ref DisarmedEvent args)
    {
        AggroPack(ent, args.Source);
    }

    private void AggroPack(Entity<NpcPackRetaliationComponent> victim, EntityUid origin)
    {
        if (!HasComp<MobStateComponent>(origin))
            return;

        if (TryComp<NpcPackRetaliationComponent>(origin, out var originPack) && originPack.Group == victim.Comp.Group)
            return;

        if (_factions.IsEntityFriendly(victim.Owner, origin))
            return;

        var map = Transform(victim).MapID;
        var query = EntityQueryEnumerator<NpcPackRetaliationComponent>();
        while (query.MoveNext(out var uid, out var pack))
        {
            if (pack.Group != victim.Comp.Group || Transform(uid).MapID != map)
                continue;

            if (TryComp<NPCRetaliationComponent>(uid, out var retaliation))
                _retaliation.TryRetaliate((uid, retaliation), origin);
            else if (!_factions.IsEntityFriendly(uid, origin))
                _factions.AggroEntity(uid, origin);
        }
    }

    public override void Update(float frameTime)
    {
        var spoken = new HashSet<(string Group, MapId Map)>();
        var query = EntityQueryEnumerator<NpcPackRetaliationComponent, NPCRetaliationComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var pack, out var retaliation, out var xform))
        {
            if (Paused(uid))
                continue;

            if (pack.HoldLines.Count == 0 || !_retaliation.HasHostileMemory(retaliation))
            {
                pack.NextSpeakCheck = null;
                continue;
            }

            var now = _timing.CurTime;
            if (pack.NextSpeakCheck is not { } nextCheck)
            {
                pack.NextSpeakCheck = now + TimeSpan.FromSeconds(_random.NextFloat(pack.SpeakCheckInterval));
                continue;
            }

            if (now < nextCheck)
                continue;

            pack.NextSpeakCheck = now + TimeSpan.FromSeconds(pack.SpeakCheckInterval);

            var key = (pack.Group, xform.MapID);
            if (spoken.Contains(key))
                continue;

            if (_nextLine.TryGetValue(key, out var next) && _timing.CurTime < next)
                continue;

            var inReach = false;
            foreach (var hostile in _retaliation.GetRememberedHostiles(retaliation))
            {
                if (!Exists(hostile))
                    continue;

                if (_transform.InRange(xform.Coordinates, Transform(hostile).Coordinates, pack.MeleeReach))
                {
                    inReach = true;
                    break;
                }
            }

            if (inReach)
                continue;

            spoken.Add(key);
            _nextLine[key] = _timing.CurTime + pack.LineCooldown;
            var line = _random.Pick(pack.HoldLines);
            _chat.TrySendInGameICMessage(uid, Loc.GetString(line), InGameICChatType.Speak, false);
        }
    }
}
