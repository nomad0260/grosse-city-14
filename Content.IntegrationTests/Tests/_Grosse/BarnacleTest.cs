#nullable enable

using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Grosse.Barnacle;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.Chat;
using Content.Shared.Chat.Prototypes;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Speech;
using Content.Shared.Speech.Muting;
using Content.Shared.Throwing;
using Content.Shared.Traits.Assorted;
using Content.Shared.Trigger.Components.Effects;
using Content.Shared.Trigger.Systems;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Zombies;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Grosse;

[TestFixture]
[TestOf(typeof(BarnacleSystem))]
public sealed class BarnacleTest : GameTest
{
    private static readonly ProtoId<EmotePrototype> ScreamEmote = "Scream";
    private static readonly ProtoId<EmotePrototype> GaspEmote = "Gasp";

    public override PoolSettings PoolSettings => PsDisconnected;

    [Test]
    public async Task GrabRestrainsStranglesAndDoesNotReleaseInCrit()
    {
        var server = Pair.Server;
        var map = await Pair.CreateTestMap();
        var ent = server.ResolveDependency<IEntityManager>();
        var mapSystem = server.System<SharedMapSystem>();

        await server.WaitAssertion(() =>
        {
            var (barnacle, human, other) = SpawnTrio(ent, map.GridCoords);
            var triggers = ent.System<TriggerSystem>();
            Assert.That(triggers.Trigger(barnacle, human), Is.True);

            var barnacleComp = ent.GetComponent<BarnacleComponent>(barnacle);
            var meta = ent.GetComponent<MetaDataComponent>(human);
            var block = ent.GetComponent<BlockMovementComponent>(human);
            Assert.Multiple(() =>
            {
                Assert.That(barnacleComp.Victim, Is.EqualTo(human));
                Assert.That(ent.GetComponent<BarnacleVictimComponent>(human).Barnacle, Is.EqualTo(barnacle));
                Assert.That(meta.EntityPrototype?.ID, Is.EqualTo("MobHuman"));
                Assert.That(ent.HasComponent<PolymorphOnTriggerComponent>(barnacle), Is.False);
                Assert.That(ent.Deleted(barnacle), Is.False);
                Assert.That(WorldDistance(ent, human, barnacle), Is.LessThan(0.05f));
                Assert.That(Transform(ent, human).ParentUid, Is.Not.EqualTo(barnacle));
                Assert.That(block.BlockInteraction, Is.True);
                Assert.That(block.BlockUse, Is.True);
                Assert.That(ent.HasComponent<MutedComponent>(human), Is.True);
                Assert.That(ent.HasComponent<PacifiedComponent>(human), Is.True);
                Assert.That(triggers.Trigger(barnacle, other), Is.False);
                Assert.That(ent.HasComponent<BarnacleVictimComponent>(other), Is.False);
            });

            var blocker = ent.System<ActionBlockerSystem>();
            var crowbar = ent.SpawnEntity("Crowbar", map.GridCoords);
            Assert.Multiple(() =>
            {
                Assert.That(blocker.CanMove(human), Is.False);
                Assert.That(blocker.CanInteract(human, null), Is.False);
                Assert.That(blocker.CanUseHeldEntity(human, crowbar), Is.False);
            });

            var speak = new SpeakAttemptEvent(human);
            ent.EventBus.RaiseLocalEvent(human, speak);
            Assert.That(speak.Cancelled, Is.True);

            var prototypes = server.ResolveDependency<IPrototypeManager>();
            var scream = new BeforeEmoteEvent(human, prototypes.Index(ScreamEmote));
            ent.EventBus.RaiseLocalEvent(human, ref scream);
            var gasp = new BeforeEmoteEvent(human, prototypes.Index(GaspEmote));
            ent.EventBus.RaiseLocalEvent(human, ref gasp);
            Assert.Multiple(() =>
            {
                Assert.That(scream.Cancelled, Is.True);
                Assert.That(gasp.Cancelled, Is.False);
            });

            var pull = new PullAttemptEvent(other, human);
            ent.EventBus.RaiseLocalEvent(human, pull);
            var dragging = new PullAttemptEvent(human, other);
            ent.EventBus.RaiseLocalEvent(human, dragging);
            var attack = new AttackAttemptEvent(human, other);
            ent.EventBus.RaiseLocalEvent(human, attack);
            var thrown = new BeforeThrowEvent(crowbar, Vector2.UnitX, 1f, human);
            ent.EventBus.RaiseLocalEvent(human, ref thrown);
            var gun = ent.SpawnEntity("WeaponPistolMk58", map.GridCoords);
            var shot = new ShotAttemptedEvent
            {
                User = human,
                Used = (gun, ent.GetComponent<GunComponent>(gun)),
                Coordinates = map.GridCoords,
            };
            ent.EventBus.RaiseLocalEvent(human, ref shot);
            Assert.Multiple(() =>
            {
                Assert.That(pull.Cancelled, Is.True);
                Assert.That(dragging.Cancelled, Is.True);
                Assert.That(attack.Cancelled, Is.True);
                Assert.That(thrown.Cancelled, Is.True);
                Assert.That(shot.Cancelled, Is.True);
            });
        });

        await server.WaitRunTicks(5);

        await server.WaitAssertion(() =>
        {
            var human = FindWithComponent<BarnacleVictimComponent>(ent);
            var damage = ent.System<DamageableSystem>();
            var thresholds = ent.System<MobThresholdSystem>();
            var mobs = ent.System<MobStateSystem>();
            Assert.That(damage.GetTotalDamage(human), Is.GreaterThanOrEqualTo((FixedPoint2) 8));

            var crit = thresholds.GetThresholdForState(human, MobState.Critical);
            damage.SetDamage(human, new DamageSpecifier { DamageDict = new() { { "Asphyxiation", crit } } });
            Assert.That(mobs.IsCritical(human), Is.True);
            Assert.That(ent.HasComponent<BarnacleVictimComponent>(human), Is.True);
        });

        await server.WaitRunTicks(Pair.SecondsToTicks(1.25f));

        await server.WaitAssertion(() =>
        {
            var human = FindWithComponent<BarnacleVictimComponent>(ent);
            var damage = ent.System<DamageableSystem>();
            var thresholds = ent.System<MobThresholdSystem>();
            var mobs = ent.System<MobStateSystem>();
            var crit = thresholds.GetThresholdForState(human, MobState.Critical);
            var held = ent.GetComponent<BarnacleVictimComponent>(human);
            Assert.Multiple(() =>
            {
                Assert.That(mobs.IsDead(human), Is.False);
                Assert.That(mobs.IsCritical(human), Is.True);
                Assert.That(WorldDistance(ent, human, held.Barnacle), Is.LessThan(0.2f));
                Assert.That(damage.GetTotalDamage(human), Is.GreaterThan(crit));
                Assert.That(ActionEnabled(ent, human, "ActionCritSuccumb"), Is.False);
                Assert.That(ActionEnabled(ent, human, "ActionCritLastWords"), Is.False);
                Assert.That(ActionEnabled(ent, human, "ActionCritFakeDeath"), Is.False);
            });
        });

        await server.WaitAssertion(() => mapSystem.DeleteMap(map.MapId));
    }

    [TestCase("Piercing")]
    [TestCase("Slash")]
    public async Task KillingBarnacleReleasesTheVictim(string damageType)
    {
        var server = Pair.Server;
        var map = await Pair.CreateTestMap();
        var ent = server.ResolveDependency<IEntityManager>();
        var mapSystem = server.System<SharedMapSystem>();
        EntityUid human = default;
        EntityUid barnacle = default;

        await server.WaitAssertion(() =>
        {
            (barnacle, human, _) = SpawnTrio(ent, map.GridCoords);
            Assert.That(ent.System<TriggerSystem>().Trigger(barnacle, human), Is.True);
        });

        await server.WaitRunTicks(5);

        FixedPoint2 heldDamage = default;
        await server.WaitAssertion(() =>
        {
            var damage = ent.System<DamageableSystem>();
            heldDamage = damage.GetTotalDamage(human);
            Assert.That(heldDamage, Is.GreaterThan(FixedPoint2.Zero));
            damage.TryChangeDamage(barnacle, new DamageSpecifier { DamageDict = new() { { damageType, 60 } } }, ignoreResistances: true);
        });

        await server.WaitRunTicks(3);

        await server.WaitAssertion(() =>
        {
            var damage = ent.System<DamageableSystem>();
            var blocker = ent.System<ActionBlockerSystem>();
            var mobs = ent.System<MobStateSystem>();
            Assert.Multiple(() =>
            {
                Assert.That(ent.Deleted(barnacle), Is.True);
                Assert.That(ent.Deleted(human), Is.False);
                Assert.That(ent.HasComponent<BarnacleVictimComponent>(human), Is.False);
                Assert.That(ent.HasComponent<BlockMovementComponent>(human), Is.False);
                Assert.That(ent.HasComponent<MutedComponent>(human), Is.False);
                Assert.That(ent.HasComponent<PacifiedComponent>(human), Is.False);
                Assert.That(mobs.IsAlive(human) || mobs.IsCritical(human), Is.True);
                Assert.That(mobs.IsDead(human), Is.False);
                Assert.That(damage.GetTotalDamage(human), Is.GreaterThan(FixedPoint2.Zero));
                Assert.That(damage.GetTotalDamage(human), Is.LessThanOrEqualTo(heldDamage));
                Assert.That(blocker.CanMove(human), Is.True);
                Assert.That(FindPrototype(ent, "MobBarnacleDead"), Is.Not.Null);
            });

            var speak = new SpeakAttemptEvent(human);
            ent.EventBus.RaiseLocalEvent(human, speak);
            Assert.That(speak.Cancelled, Is.False);
        });

        await server.WaitAssertion(() => mapSystem.DeleteMap(map.MapId));
    }

    [Test]
    public async Task VictimIsSnappedBackOntoTheTongue()
    {
        var server = Pair.Server;
        var map = await Pair.CreateTestMap();
        var ent = server.ResolveDependency<IEntityManager>();
        var mapSystem = server.System<SharedMapSystem>();
        EntityUid barnacle = default;
        EntityUid human = default;

        await server.WaitAssertion(() =>
        {
            (barnacle, human, _) = SpawnTrio(ent, map.GridCoords);
            Assert.That(ent.System<TriggerSystem>().Trigger(barnacle, human), Is.True);
            var xform = ent.System<SharedTransformSystem>();
            var coords = xform.GetMapCoordinates(human);
            xform.SetMapCoordinates(human, new MapCoordinates(coords.Position + new Vector2(0.4f, 0.2f), coords.MapId));
            Assert.That(WorldDistance(ent, human, barnacle), Is.GreaterThan(0.3f));
        });

        await server.WaitRunTicks(2);

        await server.WaitAssertion(() =>
        {
            Assert.That(ent.Deleted(human), Is.False);
            Assert.That(ent.GetComponent<BarnacleComponent>(barnacle).Victim, Is.EqualTo(human));
            Assert.That(WorldDistance(ent, human, barnacle), Is.LessThan(0.05f));
        });

        await server.WaitAssertion(() => mapSystem.DeleteMap(map.MapId));
    }

    [Test]
    public async Task CritActionsReturnWhenTheBarnacleIsKilled()
    {
        var server = Pair.Server;
        var map = await Pair.CreateTestMap();
        var ent = server.ResolveDependency<IEntityManager>();
        var mapSystem = server.System<SharedMapSystem>();
        EntityUid barnacle = default;
        EntityUid human = default;

        await server.WaitAssertion(() =>
        {
            (barnacle, human, _) = SpawnTrio(ent, map.GridCoords);
            Assert.That(ent.System<TriggerSystem>().Trigger(barnacle, human), Is.True);
            var thresholds = ent.System<MobThresholdSystem>();
            var damage = ent.System<DamageableSystem>();
            var crit = thresholds.GetThresholdForState(human, MobState.Critical);
            damage.SetDamage(human, new DamageSpecifier { DamageDict = new() { { "Asphyxiation", crit } } });
        });

        await server.WaitRunTicks(5);

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(ent.System<MobStateSystem>().IsCritical(human), Is.True);
                Assert.That(ActionEnabled(ent, human, "ActionCritSuccumb"), Is.False);
                Assert.That(ActionEnabled(ent, human, "ActionCritLastWords"), Is.False);
                Assert.That(ActionEnabled(ent, human, "ActionCritFakeDeath"), Is.False);
            });

            ent.System<DamageableSystem>().TryChangeDamage(
                barnacle,
                new DamageSpecifier { DamageDict = new() { { "Slash", 60 } } },
                ignoreResistances: true);
        });

        await server.WaitRunTicks(3);

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(ent.Deleted(barnacle), Is.True);
                Assert.That(ent.Deleted(human), Is.False);
                Assert.That(ent.System<MobStateSystem>().IsCritical(human), Is.True);
                Assert.That(ent.HasComponent<BarnacleVictimComponent>(human), Is.False);
                Assert.That(ActionEnabled(ent, human, "ActionCritSuccumb"), Is.True);
                Assert.That(ActionEnabled(ent, human, "ActionCritLastWords"), Is.True);
                Assert.That(ActionEnabled(ent, human, "ActionCritFakeDeath"), Is.True);
            });
        });

        await server.WaitAssertion(() => mapSystem.DeleteMap(map.MapId));
    }

    [Test]
    public async Task DeathDropsGearLeavesBonesAndBarnacleCanGrabAgain()
    {
        var server = Pair.Server;
        var map = await Pair.CreateTestMap();
        var ent = server.ResolveDependency<IEntityManager>();
        var mapSystem = server.System<SharedMapSystem>();
        EntityUid barnacle = default;
        EntityUid human = default;
        EntityUid crowbar = default;
        EntityUid pen = default;
        EntityUid next = default;

        await server.WaitAssertion(() =>
        {
            var hands = ent.System<SharedHandsSystem>();
            var containers = ent.System<SharedContainerSystem>();
            var inventory = ent.System<InventorySystem>();
            (barnacle, human, next) = SpawnTrio(ent, map.GridCoords);
            crowbar = ent.SpawnEntity("Crowbar", map.GridCoords);
            pen = ent.SpawnEntity("Pen", map.GridCoords);
            Assert.That(hands.TryPickupAnyHand(human, crowbar, checkActionBlocker: false), Is.True);
            Assert.That(inventory.TryGetSlotContainer(human, "pocket1", out var pocket, out _), Is.True);
            Assert.That(containers.Insert(pen, pocket!, force: true), Is.True);
            Assert.That(ent.System<TriggerSystem>().Trigger(barnacle, human), Is.True);

            var thresholds = ent.System<MobThresholdSystem>();
            var damage = ent.System<DamageableSystem>();
            var dead = thresholds.GetThresholdForState(human, MobState.Dead);
            damage.SetDamage(human, new DamageSpecifier { DamageDict = new() { { "Asphyxiation", dead } } });
        });

        await server.WaitRunTicks(5);

        await server.WaitAssertion(() =>
        {
            var bones = FindPrototype(ent, "MobBarnacleBones");
            var mobs = ent.System<MobStateSystem>();
            var barnacleComp = ent.GetComponent<BarnacleComponent>(barnacle);
            Assert.Multiple(() =>
            {
                Assert.That(ent.Deleted(human), Is.True);
                Assert.That(ent.Deleted(barnacle), Is.False);
                Assert.That(barnacleComp.Victim, Is.Null);
                Assert.That(bones, Is.Not.Null);
                Assert.That(mobs.IsDead(bones!.Value), Is.True);
                Assert.That(ent.HasComponent<UnrevivableComponent>(bones.Value), Is.True);
                Assert.That(ent.Deleted(crowbar), Is.False);
                Assert.That(ent.Deleted(pen), Is.False);
                Assert.That(Transform(ent, crowbar).ParentUid, Is.Not.EqualTo(human));
                Assert.That(Transform(ent, pen).ParentUid, Is.Not.EqualTo(human));
            });

            Assert.That(ent.System<TriggerSystem>().Trigger(barnacle, next), Is.True);
            Assert.That(ent.GetComponent<BarnacleComponent>(barnacle).Victim, Is.EqualTo(next));
        });

        await server.WaitAssertion(() => mapSystem.DeleteMap(map.MapId));
    }

    [Test]
    public async Task IgnoresZombiesAndNonHumanoids()
    {
        var server = Pair.Server;
        var map = await Pair.CreateTestMap();
        var ent = server.ResolveDependency<IEntityManager>();
        var mapSystem = server.System<SharedMapSystem>();

        await server.WaitAssertion(() =>
        {
            var triggers = ent.System<TriggerSystem>();
            var barnacle = ent.SpawnEntity("MobBarnacle", map.GridCoords);
            var zombie = ent.SpawnEntity("MobHuman", map.GridCoords);
            var corpse = ent.SpawnEntity("MobHuman", map.GridCoords);
            var tool = ent.SpawnEntity("Crowbar", map.GridCoords);
            ent.AddComponent<ZombieImmuneComponent>(zombie);
            var dead = ent.System<MobThresholdSystem>().GetThresholdForState(corpse, MobState.Dead);
            ent.System<DamageableSystem>().SetDamage(corpse, new DamageSpecifier { DamageDict = new() { { "Asphyxiation", dead } } });

            Assert.Multiple(() =>
            {
                Assert.That(ent.System<MobStateSystem>().IsDead(corpse), Is.True);
                Assert.That(triggers.Trigger(barnacle, zombie), Is.False);
                Assert.That(triggers.Trigger(barnacle, corpse), Is.False);
                Assert.That(triggers.Trigger(barnacle, tool), Is.False);
                Assert.That(ent.GetComponent<BarnacleComponent>(barnacle).Victim, Is.Null);
                Assert.That(ent.HasComponent<BarnacleVictimComponent>(zombie), Is.False);
                Assert.That(ent.HasComponent<BarnacleVictimComponent>(corpse), Is.False);
            });
        });

        await server.WaitAssertion(() => mapSystem.DeleteMap(map.MapId));
    }

    private static (EntityUid Barnacle, EntityUid Human, EntityUid Other) SpawnTrio(IEntityManager ent, EntityCoordinates coords)
    {
        return (
            ent.SpawnEntity("MobBarnacle", coords),
            ent.SpawnEntity("MobHuman", coords),
            ent.SpawnEntity("MobHuman", coords));
    }

    private static TransformComponent Transform(IEntityManager ent, EntityUid uid)
    {
        return ent.GetComponent<TransformComponent>(uid);
    }

    private static float WorldDistance(IEntityManager ent, EntityUid a, EntityUid b)
    {
        var xform = ent.System<SharedTransformSystem>();
        return (xform.GetWorldPosition(a) - xform.GetWorldPosition(b)).Length();
    }

    private static bool? ActionEnabled(IEntityManager ent, EntityUid user, string prototype)
    {
        var actions = ent.System<SharedActionsSystem>();
        foreach (var action in actions.GetActions(user))
        {
            if (ent.GetComponent<MetaDataComponent>(action).EntityPrototype?.ID != prototype)
                continue;

            return actions.IsEnabled(action.Owner);
        }

        return null;
    }

    private static EntityUid FindWithComponent<T>(IEntityManager ent) where T : IComponent
    {
        var query = ent.EntityQueryEnumerator<T>();
        Assert.That(query.MoveNext(out var uid, out _), Is.True);
        return uid;
    }

    private static EntityUid? FindPrototype(IEntityManager ent, string prototype)
    {
        var query = ent.EntityQueryEnumerator<MetaDataComponent>();
        while (query.MoveNext(out var uid, out var meta))
        {
            if (meta.EntityPrototype?.ID == prototype && !ent.Deleted(uid))
                return uid;
        }

        return null;
    }
}
