using System.Linq;
using Content.Server.Chat.Systems;
using Content.Server.NPC;
using Content.Server.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Systems;
using Content.Shared.Chat;
using Content.Shared.CombatMode;
using Content.Shared.Damage;
using Content.Shared.Examine;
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
    [Dependency] private NPCSystem _npc = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private HTNSystem _htn = default!;

    private const string VendorLeashRange = "VendorLeashRange";

    private readonly Dictionary<(string Group, MapId Map), TimeSpan> _nextLine = new();
    private readonly Dictionary<(string Group, MapId Map), TimeSpan> _nextRecall = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<NpcPackRetaliationComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<NpcPackRetaliationComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<NpcPackRetaliationComponent, DisarmedEvent>(OnDisarmed);
    }

    private void OnMapInit(Entity<NpcPackRetaliationComponent> ent, ref MapInitEvent args)
    {
        // HostileLeashRange 0 means a shooter may fire past the post. Null uses LeashRange.
        _npc.SetBlackboard(ent, VendorLeashRange, ent.Comp.HostileLeashRange ?? ent.Comp.LeashRange);

        if (!ent.Comp.AnchorToSpawn)
            return;

        var spawn = Transform(ent).Coordinates;
        ent.Comp.SpawnAnchor = spawn;
        _npc.SetBlackboard(ent, NPCBlackboard.FollowTarget, spawn);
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

            DropLeashedHostiles(uid, pack, retaliation, xform);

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

    /// <summary>
    /// Drops a chase when this member leaves the protectee, when the attacker leaves the hostile leash,
    /// or when a shooter cannot see the attacker from where it is standing.
    /// </summary>
    private void DropLeashedHostiles(
        EntityUid uid,
        NpcPackRetaliationComponent pack,
        NPCRetaliationComponent retaliation,
        TransformComponent xform)
    {
        var hasFollow = false;
        var follow = EntityCoordinates.Invalid;
        if (TryComp<HTNComponent>(uid, out var htn)
            && htn.Blackboard.TryGetValue<EntityCoordinates>(NPCBlackboard.FollowTarget, out var followed, EntityManager)
            && followed.IsValid(EntityManager))
        {
            hasFollow = true;
            follow = followed;
        }

        if (!hasFollow && !pack.RequireLineOfSight && htn == null)
            return;

        var post = pack.AnchorToSpawn && pack.SpawnAnchor.IsValid(EntityManager) ? pack.SpawnAnchor : follow;
        var hasPost = pack.AnchorToSpawn && pack.SpawnAnchor.IsValid(EntityManager) || hasFollow;
        var memberLeft = hasPost && pack.LeashRange > 0f && !_transform.InRange(xform.Coordinates, post, pack.LeashRange);
        var hostileLeash = pack.HostileLeashRange ?? pack.LeashRange;
        var droppedForDistance = false;

        foreach (var hostile in _retaliation.GetRememberedHostiles(retaliation).ToArray())
        {
            var hostileLeft = hasFollow
                && hostileLeash > 0f
                && !_transform.InRange(follow, Transform(hostile).Coordinates, hostileLeash);
            var hidden = pack.RequireLineOfSight && !_examine.InRangeUnOccluded(uid, hostile, pack.SightRange);

            if (!Exists(hostile) || memberLeft || hostileLeft || hidden)
            {
                _retaliation.ForgetHostile((uid, retaliation), hostile);
                droppedForDistance |= memberLeft || hostileLeft;
            }
        }

        // Melee combat keeps steering at the target after the plan should have ended,
        // because a follow plan is a worse branch than the stuck attack plan.
        if (!droppedForDistance && !CombatLeftThePost(uid, follow, hasFollow, hostileLeash, memberLeft))
            return;

        AbandonPlan(uid);
        if (droppedForDistance || memberLeft)
            TrySayRecall(pack, xform.MapID, follow);
    }

    private bool CombatLeftThePost(
        EntityUid uid,
        EntityCoordinates follow,
        bool hasFollow,
        float hostileLeash,
        bool memberLeft)
    {
        if (!TryGetCombatTarget(uid, out var target))
            return false;

        if (memberLeft)
            return true;

        return hasFollow
            && hostileLeash > 0f
            && !_transform.InRange(follow, Transform(target).Coordinates, hostileLeash);
    }

    private bool TryGetCombatTarget(EntityUid uid, out EntityUid target)
    {
        if (TryComp<NPCMeleeCombatComponent>(uid, out var melee) && melee.Target.IsValid())
        {
            target = melee.Target;
            return true;
        }

        if (TryComp<NPCRangedCombatComponent>(uid, out var ranged) && ranged.Target.IsValid())
        {
            target = ranged.Target;
            return true;
        }

        target = default;
        return false;
    }

    private void AbandonPlan(EntityUid uid)
    {
        if (!TryComp<HTNComponent>(uid, out var htn) || htn.Plan == null)
            return;

        _htn.ShutdownTask(htn.Plan.CurrentOperator, htn.Blackboard, HTNOperatorStatus.Failed);
        _htn.ShutdownPlan(htn);
    }

    private void TrySayRecall(NpcPackRetaliationComponent pack, MapId map, EntityCoordinates follow)
    {
        var key = (pack.Group, map);
        if (_nextRecall.TryGetValue(key, out var next) && _timing.CurTime < next)
            return;

        if (!TryFindRecallSpeaker(pack.Group, map, follow, out var speaker, out var lines))
            return;

        _nextRecall[key] = _timing.CurTime + pack.LineCooldown;
        var line = _random.Pick(lines);
        _chat.TrySendInGameICMessage(speaker, Loc.GetString(line), InGameICChatType.Speak, false);
    }

    private bool TryFindRecallSpeaker(
        string group,
        MapId map,
        EntityCoordinates follow,
        out EntityUid speaker,
        out List<LocId> lines)
    {
        if (follow.IsValid(EntityManager)
            && TryComp<NpcPackRetaliationComponent>(follow.EntityId, out var anchored)
            && anchored.Group == group
            && anchored.RecallLines.Count > 0
            && Transform(follow.EntityId).MapID == map)
        {
            speaker = follow.EntityId;
            lines = anchored.RecallLines;
            return true;
        }

        var query = EntityQueryEnumerator<NpcPackRetaliationComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var pack, out var xform))
        {
            if (pack.Group != group || xform.MapID != map || pack.RecallLines.Count == 0)
                continue;

            speaker = uid;
            lines = pack.RecallLines;
            return true;
        }

        speaker = default;
        lines = new List<LocId>();
        return false;
    }
}
