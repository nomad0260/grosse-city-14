using Content.Shared.Mindshield.Components;
using Content.Shared.Popups;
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
        SubscribeLocalEvent<RationVendorComponent, ActivatableUIOpenAttemptEvent>(OnOpenAttempt);
    }

    private void OnOpenAttempt(Entity<RationVendorComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        var hasTag = _tag.HasTag(args.User, ent.Comp.RequiredTag);
        var shielded = HasComp<MindShieldComponent>(args.User);

        if (shielded)
            _popup.PopupEntity(Loc.GetString(ent.Comp.MindshieldMessage), ent, args.User);

        if (hasTag)
            return;

        args.Cancel();
        if (!shielded && !args.Silent)
            _popup.PopupEntity(Loc.GetString(ent.Comp.DeniedMessage), ent, args.User);
    }
}
