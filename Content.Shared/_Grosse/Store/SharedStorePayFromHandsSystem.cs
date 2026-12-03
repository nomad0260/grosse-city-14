using System.Linq;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Stacks;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._Grosse.Store;

/// <summary>
/// Counts and spends <see cref="CurrencyComponent"/> items the buyer is holding.
/// Which currencies count comes from the store whitelist, not from a particular prototype.
/// </summary>
public sealed partial class SharedStorePayFromHandsSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedStackSystem _stack = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StorePayFromHandsComponent, CurrencyInsertAttemptEvent>(OnInsert);
        SubscribeLocalEvent<StorePayFromHandsComponent, StoreHeldCurrencyEvent>(OnHeldCurrency);
    }

    private void OnInsert(Entity<StorePayFromHandsComponent> ent, ref CurrencyInsertAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnHeldCurrency(Entity<StorePayFromHandsComponent> ent, ref StoreHeldCurrencyEvent args)
    {
        args.Balance = GetInHands(args.User, args.Store);
    }

    public Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> GetInHands(EntityUid user, StoreComponent store)
    {
        var totals = new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2>();
        foreach (var currency in store.CurrencyWhitelist)
            totals[currency] = FixedPoint2.Zero;

        if (!TryComp<HandsComponent>(user, out var hands))
            return totals;

        foreach (var held in _hands.EnumerateHeld((user, hands)))
        {
            if (!TryComp<CurrencyComponent>(held, out var currency))
                continue;

            var count = TryComp<StackComponent>(held, out var stack) ? stack.Count : 1;
            foreach (var (id, pricePer) in currency.Price)
            {
                if (!totals.ContainsKey(id))
                    continue;

                totals[id] += pricePer * count;
            }
        }

        return totals;
    }

    public bool TryConsume(EntityUid buyer, StoreComponent store, IReadOnlyDictionary<ProtoId<CurrencyPrototype>, FixedPoint2> cost)
    {
        var totals = GetInHands(buyer, store);
        foreach (var (currency, amount) in cost)
        {
            if (amount <= FixedPoint2.Zero)
                continue;

            if (!totals.TryGetValue(currency, out var have) || have < amount)
                return false;
        }

        foreach (var (currency, amount) in cost)
        {
            if (amount <= FixedPoint2.Zero)
                continue;

            Consume(buyer, currency, amount);
        }

        return true;
    }

    private void Consume(EntityUid buyer, ProtoId<CurrencyPrototype> currency, FixedPoint2 amount)
    {
        if (!TryComp<HandsComponent>(buyer, out var hands))
            return;

        var remaining = amount;
        foreach (var held in _hands.EnumerateHeld((buyer, hands)).ToList())
        {
            if (remaining <= FixedPoint2.Zero)
                break;

            if (!TryComp<CurrencyComponent>(held, out var currencyComp)
                || !currencyComp.Price.TryGetValue(currency, out var unit)
                || unit <= FixedPoint2.Zero)
                continue;

            var count = TryComp<StackComponent>(held, out var stack) ? stack.Count : 1;
            var units = 0;
            var left = remaining;
            while (units < count && left > FixedPoint2.Zero)
            {
                left -= unit;
                units++;
            }

            remaining -= unit * units;
            if (stack != null)
                _stack.SetCount((held, stack), count - units);
            else if (units > 0)
                QueueDel(held);
        }
    }
}
