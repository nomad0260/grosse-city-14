using Content.Shared.Interaction;
using Content.Shared.Mindshield.Components;
using Content.Shared.Popups;
using Content.Shared.Strip;
using Content.Shared.Tag;
using Content.Shared.UserInterface;

namespace Content.Shared._Grosse.Ration;

public sealed partial class RationVendorSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TagSystem _tag = default!;

    public override void Initialize()
    {
        base.Initialize();
        // Empty-hand click is a hug, and E opens the strip menu. Both of those swallow the answer.
        SubscribeLocalEvent<RationVendorComponent, InteractHandEvent>(OnInteractHand,
            before: [typeof(InteractionPopupSystem)]);
        SubscribeLocalEvent<RationVendorComponent, ActivateInWorldEvent>(OnActivate,
            before: [typeof(SharedStrippableSystem), typeof(InteractionPopupSystem)]);
        SubscribeLocalEvent<RationVendorComponent, ActivatableUIOpenAttemptEvent>(OnOpenAttempt);
    }

    private void OnInteractHand(Entity<RationVendorComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || args.User == ent.Owner)
            return;

        if (!CanOpenStore(ent, args.User))
        {
            Refuse(ent, args.User, silent: false);
            args.Handled = true;
            return;
        }

        var activate = new ActivateInWorldEvent(args.User, ent.Owner, complex: true);
        RaiseLocalEvent(ent.Owner, activate);
        args.Handled = true;
    }

    private void OnActivate(Entity<RationVendorComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex || args.User == ent.Owner)
            return;

        if (CanOpenStore(ent, args.User))
            return;

        Refuse(ent, args.User, silent: false);
        args.Handled = true;
    }

    private void OnOpenAttempt(Entity<RationVendorComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (!CanOpenStore(ent, args.User))
        {
            args.Cancel();
            Refuse(ent, args.User, args.Silent);
            return;
        }

        if (HasComp<MindShieldComponent>(args.User))
            _popup.PopupEntity(Loc.GetString(ent.Comp.MindshieldMessage), ent, args.User);
    }

    private bool CanOpenStore(Entity<RationVendorComponent> ent, EntityUid user)
    {
        return _tag.HasTag(user, ent.Comp.RequiredTag);
    }

    private void Refuse(Entity<RationVendorComponent> ent, EntityUid user, bool silent)
    {
        if (HasComp<MindShieldComponent>(user))
        {
            _popup.PopupEntity(Loc.GetString(ent.Comp.MindshieldMessage), ent, user);
            return;
        }

        if (!silent)
            _popup.PopupEntity(Loc.GetString(ent.Comp.DeniedMessage), ent, user);
    }
}
