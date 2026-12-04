#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client.Popups;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Interaction;
using Content.Server._Grosse.Npc;
using Content.Server.NPC;
using Content.Server.NPC.Components;
using Content.Server.NPC.Systems;
using Content.Server.Store.Systems;
using Content.Shared._Grosse.Ration;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mindshield.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.Stacks;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Content.Shared.Tag;
using Content.Shared.UserInterface;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.UnitTesting;

namespace Content.IntegrationTests.Tests._Grosse;

/// <summary>
/// Shop access and hand payment. The prototypes live in this fixture, so deleting the
/// content listing "Ошибка" (or the whole RationVendor catalog) does not fail the test.
/// </summary>
[TestFixture]
public sealed class RationVendorTest : GameTest
{
    private static readonly ProtoId<TagPrototype> ClientTag = "TestRationClient";
    private const string PayId = "TestRationPay";
    private const string ProductId = "TestRationVendorProduct";
    private const string ListingId = "TestRationVendorListing";

    // TestRationGuard leashRange. InRange drops the chase once the distance is no longer shorter than this.
    private const float LeashInside = 3f;
    private const float LeashEdge = 4f;

    [TestPrototypes]
    private const string Prototypes = @"
- type: Tag
  id: TestRationClient

- type: currency
  id: TestRationPay
  displayName: test-ration-pay
  canWithdraw: false

- type: stack
  id: TestRationPay
  name: test-ration-pay
  spawn: TestRationPay
  maxCount: 10

- type: entity
  id: TestRationPay
  parent: BaseItem
  components:
  - type: Stack
    stackType: TestRationPay
    count: 1
  - type: Currency
    price:
      TestRationPay: 1

- type: entity
  id: TestRationVendorProduct
  parent: BaseItem
  name: test ration product

- type: storeCategory
  id: TestRationVendorShop
  name: test-ration-vendor-shop

- type: listing
  id: TestRationVendorListing
  name: test-ration-vendor-listing
  productEntity: TestRationVendorProduct
  cost:
    TestRationPay: 1
  categories:
  - TestRationVendorShop

- type: entity
  id: TestRationVendor
  components:
  - type: ActivatableUI
    key: enum.StoreUiKey.Key
  - type: UserInterface
    interfaces:
      enum.StoreUiKey.Key:
        type: StoreBoundUserInterface
  - type: Store
    categories:
    - TestRationVendorShop
    currencyWhitelist:
    - TestRationPay
    balance:
      TestRationPay: 0
  - type: StorePayFromHands
  - type: RationVendor
    requiredTag: TestRationClient
  - type: InteractionPopup
    successChance: 1
    interactSuccessString: hugging-success-generic
    messagePerceivedByOthers: hugging-success-generic-others

- type: entity
  id: TestRationProtectee
  components:
  - type: MobState
  - type: NpcFactionMember
    factions:
    - SimpleNeutral

- type: entity
  id: TestRationGuard
  components:
  - type: MobState
  - type: NpcFactionMember
    factions:
    - SimpleNeutral
  - type: NPCRetaliation
    attackMemoryLength: 1
  - type: FactionException
  - type: NpcPackRetaliation
    group: TestRationPack
    leashRange: 4
  - type: HTN
    enabled: false
    rootTask:
      task: IdleCompound

- type: entity
  id: TestRationShooter
  components:
  - type: MobState
  - type: NpcFactionMember
    factions:
    - SimpleNeutral
  - type: NPCRetaliation
    attackMemoryLength: 30
  - type: FactionException
  - type: NpcPackRetaliation
    group: TestRationPack
    anchorToSpawn: true
    leashRange: 3
    hostileLeashRange: 0
    requireLineOfSight: true
    sightRange: 10
  - type: HTN
    enabled: false
    rootTask:
      task: IdleCompound

- type: entity
  id: TestRationAttacker
  components:
  - type: MobState
  - type: NpcFactionMember
    factions:
    - SimpleHostile
";

    [Test]
    public async Task AccessAndHandPaymentIgnoreContentCatalog()
    {
        var server = Pair.Server;
        var map = await Pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var ent = server.EntMan;
            var hands = ent.System<SharedHandsSystem>();
            var tags = ent.System<TagSystem>();
            var storeSystem = ent.System<StoreSystem>();

            var vendor = ent.SpawnEntity("TestRationVendor", map.GridCoords);
            var store = ent.GetComponent<StoreComponent>(vendor);
            storeSystem.RefreshAllListings(store);

            Assert.That(store.Categories.Select(category => category.Id), Does.Not.Contain("RationVendor"));
            Assert.That(store.CurrencyWhitelist.Select(currency => currency.Id), Does.Not.Contain("CouponC17"));
            Assert.That(store.FullListingsCatalog.Any(listing => listing.ID == ListingId), Is.True);

            var stranger = ent.SpawnEntity("MobHuman", map.GridCoords);
            var shielded = ent.SpawnEntity("MobHuman", map.GridCoords);
            var client = ent.SpawnEntity("MobHuman", map.GridCoords);
            ent.EnsureComponent<MindShieldComponent>(shielded);
            tags.AddTag(client, ClientTag);

            Assert.That(OpenAttempt(ent, vendor, stranger).Cancelled, Is.True);
            Assert.That(OpenAttempt(ent, vendor, shielded).Cancelled, Is.True);
            Assert.That(OpenAttempt(ent, vendor, client).Cancelled, Is.False);

            var cash = ent.SpawnEntity(PayId, map.GridCoords);
            Assert.That(hands.TryPickup(client, cash), Is.True, "buyer could not hold the test currency");

            var message = new StoreBuyListingMessage(ListingId, null) { Actor = client };
            ent.EventBus.RaiseLocalEvent(vendor, message);

            Assert.That(ent.GetComponent<StackComponent>(cash).Count, Is.EqualTo(0));
            Assert.That(store.Balance[PayId], Is.EqualTo(FixedPoint2.Zero));

            var bought = hands.EnumerateHeld(client)
                .Select(held => ent.GetComponent<MetaDataComponent>(held).EntityPrototype?.ID)
                .Where(id => id == ProductId)
                .ToList();
            Assert.That(bought, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task GuardsLoseInterestAfterMemoryExpires()
    {
        var server = Pair.Server;
        var map = await Pair.CreateTestMap();
        EntityUid guard = default;
        EntityUid attacker = default;

        await server.WaitAssertion(() =>
        {
            (guard, attacker, _) = SpawnChase(server.EntMan, map);
            Assert.That(IsChasing(server.EntMan, guard, attacker), Is.True);
        });

        await server.WaitRunTicks(Pair.SecondsToTicks(0.2f));
        await server.WaitAssertion(() =>
            Assert.That(IsChasing(server.EntMan, guard, attacker), Is.True, "chase dropped before the memory expired"));

        await server.WaitRunTicks(Pair.SecondsToTicks(1.2f));
        await server.WaitAssertion(() =>
            Assert.That(IsChasing(server.EntMan, guard, attacker), Is.False));
    }

    [Test]
    public async Task GuardsLoseInterestWhenFarFromProtectee()
    {
        var server = Pair.Server;
        var map = await Pair.CreateTestMap();
        EntityUid guard = default;
        EntityUid attacker = default;
        EntityUid protectee = default;

        await server.WaitAssertion(() =>
        {
            (guard, attacker, protectee) = SpawnChase(server.EntMan, map);
            Assert.That(IsChasing(server.EntMan, guard, attacker), Is.True);
        });

        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
        {
            Assert.That(IsChasing(server.EntMan, guard, attacker), Is.True, "chase dropped while everyone was still on the protectee");

            var xform = server.EntMan.System<SharedTransformSystem>();
            xform.SetWorldPosition(attacker, xform.GetWorldPosition(protectee) + new Vector2(LeashInside, 0));
        });

        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
        {
            Assert.That(IsChasing(server.EntMan, guard, attacker), Is.True, "chase dropped while the attacker was still inside the leash");

            var xform = server.EntMan.System<SharedTransformSystem>();
            xform.SetWorldPosition(attacker, xform.GetWorldPosition(protectee) + new Vector2(LeashEdge, 0));
        });

        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
        {
            Assert.That(IsChasing(server.EntMan, guard, attacker), Is.False, "attacker left the leash and the guard kept the chase");

            var xform = server.EntMan.System<SharedTransformSystem>();
            xform.SetWorldPosition(attacker, xform.GetWorldPosition(protectee));
            var retaliation = server.EntMan.System<NPCRetaliationSystem>();
            retaliation.TryRetaliate(
                (guard, server.EntMan.GetComponent<NPCRetaliationComponent>(guard)),
                attacker);
            Assert.That(IsChasing(server.EntMan, guard, attacker), Is.True);

            xform.SetWorldPosition(guard, xform.GetWorldPosition(protectee) + new Vector2(LeashEdge, 0));
        });

        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
            Assert.That(IsChasing(server.EntMan, guard, attacker), Is.False, "guard left the protectee and kept the chase"));
    }

    [Test]
    public async Task ShooterLosesInterestWhenItCannotSeeTheTarget()
    {
        var server = Pair.Server;
        var map = await Pair.CreateTestMap();
        EntityUid shooter = default;
        EntityUid attacker = default;
        EntityUid protectee = default;

        await server.WaitAssertion(() =>
        {
            var ent = server.EntMan;
            var xform = ent.System<SharedTransformSystem>();
            protectee = ent.SpawnEntity("TestRationProtectee", map.GridCoords);
            shooter = ent.SpawnEntity("TestRationShooter", map.GridCoords);
            attacker = ent.SpawnEntity("TestRationAttacker", map.GridCoords);
            xform.SetWorldPosition(attacker, xform.GetWorldPosition(shooter) + new Vector2(6, 0));
            ent.System<NPCRetaliationSystem>().TryRetaliate(
                (shooter, ent.GetComponent<NPCRetaliationComponent>(shooter)),
                attacker);
            Assert.That(IsChasing(ent, shooter, attacker), Is.True);
        });

        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
        {
            Assert.That(IsChasing(server.EntMan, shooter, attacker), Is.True, "shooter dropped a target it could still see from its spawn");

            var xform = server.EntMan.System<SharedTransformSystem>();
            xform.SetWorldPosition(shooter, xform.GetWorldPosition(shooter) + new Vector2(4, 0));
        });

        await server.WaitRunTicks(2);
        await server.WaitAssertion(() =>
        {
            Assert.That(IsChasing(server.EntMan, shooter, attacker), Is.False, "shooter kept the chase after leaving its 3-tile spawn");

            var ent = server.EntMan;
            var xform = ent.System<SharedTransformSystem>();
            var spawn = ent.GetComponent<NpcPackRetaliationComponent>(shooter).SpawnAnchor;
            xform.SetCoordinates(shooter, spawn);
            ent.System<NPCRetaliationSystem>().TryRetaliate(
                (shooter, ent.GetComponent<NPCRetaliationComponent>(shooter)),
                attacker);
            ent.SpawnEntity("WallSolid", new EntityCoordinates(map.Grid, map.GridCoords.Position + new Vector2(3, 0)));
        });

        await server.WaitRunTicks(5);
        await server.WaitAssertion(() =>
            Assert.That(IsChasing(server.EntMan, shooter, attacker), Is.False, "shooter kept a target hidden from its post"));
    }

    private static (EntityUid Guard, EntityUid Attacker, EntityUid Protectee) SpawnChase(IEntityManager ent, TestMapData map)
    {
        var protectee = ent.SpawnEntity("TestRationProtectee", map.GridCoords);
        var guard = ent.SpawnEntity("TestRationGuard", map.GridCoords);
        var attacker = ent.SpawnEntity("TestRationAttacker", map.GridCoords);
        ent.System<NPCSystem>().SetBlackboard(guard, NPCBlackboard.FollowTarget, new EntityCoordinates(protectee, Vector2.Zero));
        ent.System<NPCRetaliationSystem>().TryRetaliate(
            (guard, ent.GetComponent<NPCRetaliationComponent>(guard)),
            attacker);
        return (guard, attacker, protectee);
    }

    private static bool IsChasing(IEntityManager ent, EntityUid guard, EntityUid attacker)
    {
        return ent.System<NpcFactionSystem>().GetHostiles(guard).Contains(attacker);
    }

    /// <summary>
    /// Refusing the store must still produce a line. The access test opens the UI silently, so it would not catch a mute vendor.
    /// </summary>
    [Test]
    public async Task VendorSaysSomethingWhenRefusingUi()
    {
        var server = Pair.Server;
        var client = Pair.Client;
        var map = await Pair.CreateTestMap();
        EntityUid vendor = default;
        EntityUid buyer = default;
        string denied = "";

        await server.WaitAssertion(() =>
        {
            var ent = server.EntMan;
            vendor = ent.SpawnEntity("TestRationVendor", map.GridCoords);
            buyer = ent.SpawnEntity("MobHuman", map.GridCoords);
            denied = Loc.GetString(ent.GetComponent<RationVendorComponent>(vendor).DeniedMessage);
            Assert.That(denied, Is.Not.Empty);
            Assert.That(ServerSession, Is.Not.Null);
            server.PlayerMan.SetAttachedEntity(ServerSession, buyer);
        });

        await RunTicksSync(5);
        await server.WaitAssertion(() =>
            Assert.That(Open(server.EntMan, vendor, buyer, silent: false).Cancelled, Is.True));
        await RunTicksSync(5);
        await client.WaitAssertion(() =>
            Assert.That(PopupTexts(client), Does.Contain(denied)));
    }

    /// <summary>
    /// An empty-hand click is a hug on a person. Without the tag that click must still be the vendor answering, not a silent hug.
    /// </summary>
    [Test]
    public async Task VendorAnswersWhenTalkedToWithoutTag()
    {
        var server = Pair.Server;
        var client = Pair.Client;
        var map = await Pair.CreateTestMap();
        EntityUid vendor = default;
        EntityUid buyer = default;
        string denied = "";

        await server.WaitAssertion(() =>
        {
            var ent = server.EntMan;
            vendor = ent.SpawnEntity("TestRationVendor", map.GridCoords);
            buyer = ent.SpawnEntity("MobHuman", map.GridCoords);
            denied = Loc.GetString(ent.GetComponent<RationVendorComponent>(vendor).DeniedMessage);
            Assert.That(ServerSession, Is.Not.Null);
            server.PlayerMan.SetAttachedEntity(ServerSession, buyer);
        });

        await RunTicksSync(5);
        await server.WaitAssertion(() =>
        {
            var talk = new InteractHandEvent(buyer, vendor);
            server.EntMan.EventBus.RaiseLocalEvent(vendor, talk);
            Assert.That(talk.Handled, Is.True, "talking to the vendor was left for the hug");

            var activate = new ActivateInWorldEvent(buyer, vendor, complex: true);
            server.EntMan.EventBus.RaiseLocalEvent(vendor, activate);
            Assert.That(activate.Handled, Is.True, "activating the vendor was left for the strip menu");
        });
        await RunTicksSync(5);
        await client.WaitAssertion(() =>
            Assert.That(PopupTexts(client).Any(text => text.StartsWith(denied)), Is.True));
    }

    private static ActivatableUIOpenAttemptEvent Open(IEntityManager ent, EntityUid vendor, EntityUid user, bool silent)
    {
        var attempt = new ActivatableUIOpenAttemptEvent(user, silent);
        ent.EventBus.RaiseLocalEvent(vendor, attempt);
        return attempt;
    }

    private static List<string> PopupTexts(RobustIntegrationTest.ClientIntegrationInstance client)
    {
        return client.EntMan.System<PopupSystem>().WorldLabels.Select(label => label.Text).ToList();
    }

    private static ActivatableUIOpenAttemptEvent OpenAttempt(IEntityManager ent, EntityUid vendor, EntityUid user)
    {
        var attempt = new ActivatableUIOpenAttemptEvent(user, silent: true);
        ent.EventBus.RaiseLocalEvent(vendor, attempt);
        return attempt;
    }
}
