using System.Numerics;
using Content.Server.Chat;
using Content.Server.Chat.Systems;
using Content.Server.Popups;
using Content.Shared.ActionBlocker;
using Content.Shared.Destructible;
using Content.Shared.Actions;
using Content.Shared.Buckle;
using Content.Shared.Chat;
using Content.Shared.Chat.Prototypes;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Popups;
using Content.Shared.Speech.Muting;
using Content.Shared.Throwing;
using Content.Shared.Trigger;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Grosse.Barnacle;

public sealed partial class BarnacleSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private AutoEmoteSystem _autoEmote = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedBuckleSystem _buckle = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BarnacleComponent, TriggerEvent>(OnTrigger);
        SubscribeLocalEvent<BarnacleComponent, DestructionAttemptEvent>(OnDestructionAttempt);
        SubscribeLocalEvent<BarnacleComponent, ComponentShutdown>(OnBarnacleShutdown);

        SubscribeLocalEvent<BarnacleVictimComponent, MobStateChangedEvent>(OnVictimState);
        SubscribeLocalEvent<BarnacleVictimComponent, ComponentShutdown>(OnVictimShutdown);
        SubscribeLocalEvent<BarnacleVictimComponent, PullAttemptEvent>(OnPullAttempt);
        SubscribeLocalEvent<BarnacleVictimComponent, BeforeEmoteEvent>(OnBeforeEmote);
        SubscribeLocalEvent<BarnacleVictimComponent, AttackAttemptEvent>(OnAttackAttempt);
        SubscribeLocalEvent<BarnacleVictimComponent, BeforeThrowEvent>(OnBeforeThrow);
        SubscribeLocalEvent<BarnacleVictimComponent, ShotAttemptedEvent>(OnShotAttempted);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<BarnacleComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Victim is not { } victim)
                continue;

            if (Paused(uid) || !Exists(victim) || TerminatingOrDeleted(victim))
            {
                comp.Victim = null;
                continue;
            }

            Hold(uid, victim);

            if (!TryComp<BarnacleVictimComponent>(victim, out var victimComp))
                continue;

            LockActions(victim, victimComp);

            if (_mobState.IsDead(victim))
            {
                Digest((uid, comp), victim);
                continue;
            }

            if (comp.NextStrangle > _timing.CurTime)
                continue;

            comp.NextStrangle += comp.StrangleInterval;
            if (comp.NextStrangle <= _timing.CurTime)
                comp.NextStrangle = _timing.CurTime + comp.StrangleInterval;

            _damage.TryChangeDamage(victim, comp.StrangleDamage, ignoreResistances: true, interruptsDoAfters: false, origin: uid);

            if (comp.Victim == victim && TryComp<BarnacleVictimComponent>(victim, out victimComp))
                LockActions(victim, victimComp);
        }
    }

    private void OnTrigger(Entity<BarnacleComponent> ent, ref TriggerEvent args)
    {
        if (args.Handled || args.User is not { } victim)
            return;

        if (ent.Comp.Victim != null || TerminatingOrDeleted(ent) || TerminatingOrDeleted(victim))
            return;

        if (victim == ent.Owner
            || HasComp<BarnacleVictimComponent>(victim)
            || !TryComp<MobStateComponent>(victim, out _)
            || _mobState.IsDead(victim))
            return;

        Grab(ent, victim);
        args.Handled = true;
    }

    private void OnDestructionAttempt(Entity<BarnacleComponent> ent, ref DestructionAttemptEvent args)
    {
        Release(ent, popup: true);
        OrphanChildren(ent);
    }

    private void OnBarnacleShutdown(Entity<BarnacleComponent> ent, ref ComponentShutdown args)
    {
        Release(ent, popup: true);
        OrphanChildren(ent);
    }

    private void OnVictimState(Entity<BarnacleVictimComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        if (!TryComp<BarnacleComponent>(ent.Comp.Barnacle, out var barnacle))
            return;

        Digest((ent.Comp.Barnacle, barnacle), ent);
    }

    private void OnVictimShutdown(Entity<BarnacleVictimComponent> ent, ref ComponentShutdown args)
    {
        if (TryComp<BarnacleComponent>(ent.Comp.Barnacle, out var barnacle) && barnacle.Victim == ent.Owner)
            barnacle.Victim = null;

        Restore(ent);
    }

    private void OnPullAttempt(Entity<BarnacleVictimComponent> ent, ref PullAttemptEvent args)
    {
        if (args.PullerUid == ent.Owner || args.PulledUid == ent.Owner)
            args.Cancelled = true;
    }

    private void OnBeforeEmote(Entity<BarnacleVictimComponent> ent, ref BeforeEmoteEvent args)
    {
        if (args.Emote.ID == ent.Comp.AllowedEmote)
            return;

        args.Cancel();
        args.Blocker = ent.Comp.Barnacle;
    }

    private void OnAttackAttempt(Entity<BarnacleVictimComponent> ent, ref AttackAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnBeforeThrow(Entity<BarnacleVictimComponent> ent, ref BeforeThrowEvent args)
    {
        args.Cancelled = true;
    }

    private void OnShotAttempted(Entity<BarnacleVictimComponent> ent, ref ShotAttemptedEvent args)
    {
        if (args.User == ent.Owner)
            args.Cancel();
    }

    private void Grab(Entity<BarnacleComponent> barnacle, EntityUid victim)
    {
        _containers.TryRemoveFromContainer(victim, force: true);
        _buckle.TryUnbuckle((victim, null), victim, popup: false);
        BreakPulls(victim);
        Hold(barnacle, victim);

        var victimComp = EnsureComp<BarnacleVictimComponent>(victim);
        victimComp.Barnacle = barnacle;

        if (_prototypes.TryIndex<AutoEmotePrototype>(barnacle.Comp.GaspEmote, out var auto))
            victimComp.AllowedEmote = auto.EmoteId;

        ApplyRestraints(victim, victimComp, barnacle.Comp.GaspEmote);
        LockActions(victim, victimComp);

        barnacle.Comp.Victim = victim;
        barnacle.Comp.NextStrangle = _timing.CurTime;

        _audio.PlayPvs(barnacle.Comp.GrabSound, barnacle);
        _audio.PlayPvs(barnacle.Comp.AttackSound, barnacle);
        _popup.PopupEntity(Loc.GetString("barnacle-polymorph-popup"), victim, victim, PopupType.LargeCaution);
    }

    private void ApplyRestraints(EntityUid victim, BarnacleVictimComponent comp, string gaspEmote)
    {
        if (TryComp<BlockMovementComponent>(victim, out var movement))
        {
            comp.HadBlockMovement = true;
            comp.OldBlockInteraction = movement.BlockInteraction;
            comp.OldBlockUse = movement.BlockUse;
            movement.BlockInteraction = true;
            movement.BlockUse = true;
        }
        else
        {
            EnsureComp<BlockMovementComponent>(victim);
            comp.AddedBlockMovement = true;
        }

        comp.AddedMuted = !HasComp<MutedComponent>(victim);
        if (comp.AddedMuted)
            EnsureComp<MutedComponent>(victim);

        comp.AddedPacified = !HasComp<PacifiedComponent>(victim);
        if (comp.AddedPacified)
            EnsureComp<PacifiedComponent>(victim);

        comp.AddedAutoEmote = !HasComp<AutoEmoteComponent>(victim);
        EnsureComp<AutoEmoteComponent>(victim);
        comp.AddedGasp = _autoEmote.AddEmote(victim, gaspEmote);
    }

    private void LockActions(EntityUid victim, BarnacleVictimComponent comp)
    {
        var enabled = new List<EntityUid>();
        foreach (var action in _actions.GetActions(victim))
        {
            if (_actions.IsEnabled(action.Owner))
                enabled.Add(action);
        }

        foreach (var action in enabled)
        {
            _actions.SetEnabled(action, false);
            comp.DisabledActions.Add(action);
        }
    }

    private void Hold(EntityUid barnacle, EntityUid victim)
    {
        // Keep the victim on the map. Parenting them to the barnacle deletes them when it is shot.
        var coords = _transform.GetMapCoordinates(barnacle);
        if (coords.MapId == MapId.Nullspace)
            return;

        _transform.SetMapCoordinates(victim, coords);
    }

    private void OrphanChildren(EntityUid uid)
    {
        if (!TryComp(uid, out TransformComponent? xform))
            return;

        var coords = _transform.GetMapCoordinates(uid);
        if (coords.MapId == MapId.Nullspace)
            return;

        var children = new List<EntityUid>();
        var enumerator = xform.ChildEnumerator;
        while (enumerator.MoveNext(out var child))
            children.Add(child);
        enumerator.Dispose();

        foreach (var child in children)
        {
            if (Exists(child) && !TerminatingOrDeleted(child))
                _transform.SetMapCoordinates(child, coords);
        }
    }

    private void Release(Entity<BarnacleComponent> barnacle, bool popup)
    {
        if (barnacle.Comp.Victim is not { } victim)
            return;

        barnacle.Comp.Victim = null;

        if (!Exists(victim) || TerminatingOrDeleted(victim))
            return;

        Detach(victim);

        var showPopup = popup && !_mobState.IsDead(victim);
        if (HasComp<BarnacleVictimComponent>(victim))
            RemComp<BarnacleVictimComponent>(victim);

        if (showPopup)
            _popup.PopupEntity(Loc.GetString("barnacle-exit-polymorph-popup"), victim, victim, PopupType.Medium);
    }

    private void Digest(Entity<BarnacleComponent> barnacle, EntityUid victim)
    {
        if (barnacle.Comp.Victim != victim)
            return;

        barnacle.Comp.Victim = null;

        if (!Exists(victim) || TerminatingOrDeleted(victim))
            return;

        _audio.PlayPvs(barnacle.Comp.DigestSound, barnacle);
        BreakPulls(victim);
        var coords = _transform.GetMapCoordinates(victim);
        Detach(victim);
        DropGear(victim);

        if (coords.MapId != MapId.Nullspace)
            Spawn(barnacle.Comp.Bones, coords);

        if (HasComp<BarnacleVictimComponent>(victim))
            RemComp<BarnacleVictimComponent>(victim);

        QueueDel(victim);
    }

    private void Detach(EntityUid victim)
    {
        var coords = _transform.GetMapCoordinates(victim);
        _transform.AttachToGridOrMap(victim);
        if (coords.MapId != MapId.Nullspace)
            _transform.SetMapCoordinates(victim, coords);
    }

    private void DropGear(EntityUid victim)
    {
        _hands.DropAll((victim, null), checkActionBlocker: false, doDropInteraction: false);

        if (TryComp<InventoryComponent>(victim, out var inventory))
        {
            var slots = new List<string>();
            var enumerator = _inventory.GetSlotEnumerator((victim, inventory));
            while (enumerator.MoveNext(out var container, out var slot))
            {
                if (container.ContainedEntity != null)
                    slots.Add(slot.Name);
            }

            foreach (var slot in slots)
                _inventory.TryUnequip(victim, victim, slot, silent: true, force: true);
        }

        _hands.DropAll((victim, null), checkActionBlocker: false, doDropInteraction: false);
    }

    private void BreakPulls(EntityUid victim)
    {
        if (_pulling.GetPulling(victim) is { } pulling && TryComp<PullableComponent>(pulling, out var pullingComp))
            _pulling.TryStopPull(pulling, pullingComp, victim);

        if (TryComp<PullableComponent>(victim, out var pullable))
            _pulling.TryStopPull(victim, pullable, victim);
    }

    private void Restore(Entity<BarnacleVictimComponent> ent)
    {
        if (ent.Comp.Restored || !Exists(ent))
            return;

        ent.Comp.Restored = true;

        if (ent.Comp.AddedBlockMovement)
        {
            RemComp<BlockMovementComponent>(ent);
            // Shutdown refreshes CanMove while this component is still attached, so the block sticks.
            _blocker.UpdateCanMove(ent);
        }
        else if (ent.Comp.HadBlockMovement && TryComp<BlockMovementComponent>(ent, out var movement))
        {
            movement.BlockInteraction = ent.Comp.OldBlockInteraction;
            movement.BlockUse = ent.Comp.OldBlockUse;
            _blocker.UpdateCanMove(ent);
        }

        if (ent.Comp.AddedMuted)
            RemComp<MutedComponent>(ent);

        if (ent.Comp.AddedPacified)
            RemComp<PacifiedComponent>(ent);

        if (ent.Comp.AddedGasp && TryComp<BarnacleComponent>(ent.Comp.Barnacle, out var barnacle))
            _autoEmote.RemoveEmote(ent, barnacle.GaspEmote, removeEmpty: ent.Comp.AddedAutoEmote);

        foreach (var action in ent.Comp.DisabledActions)
        {
            if (!TerminatingOrDeleted(action))
                _actions.SetEnabled(action, true);
        }

        ent.Comp.DisabledActions.Clear();
    }
}
