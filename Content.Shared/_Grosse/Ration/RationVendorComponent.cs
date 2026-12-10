using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Shared._Grosse.Ration;

/// <summary>
/// Opens the store only for a mob carrying <see cref="RequiredTag"/>.
/// A mindshield without that tag gets a greeting and nothing else.
/// </summary>
[RegisterComponent]
public sealed partial class RationVendorComponent : Component
{
    [DataField(required: true)]
    public ProtoId<TagPrototype> RequiredTag;

    [DataField]
    public LocId DeniedMessage = "ration-vendor-get-out";

    [DataField]
    public LocId MindshieldMessage = "ration-vendor-greeting";
}
