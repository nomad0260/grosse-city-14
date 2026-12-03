#nullable enable

using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server.Store.Systems;
using Content.Shared._Grosse.Ration;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mindshield.Components;
using Content.Shared.Stacks;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Content.Shared.Tag;
using Content.Shared.UserInterface;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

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

    private static ActivatableUIOpenAttemptEvent OpenAttempt(IEntityManager ent, EntityUid vendor, EntityUid user)
    {
        var attempt = new ActivatableUIOpenAttemptEvent(user, silent: true);
        ent.EventBus.RaiseLocalEvent(vendor, attempt);
        return attempt;
    }
}
