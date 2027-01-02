using Content.Shared._Grosse.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom.Prototype.Array;

namespace Content.Shared.Guidebook;

public sealed partial class GuideEntryPrototype : IInheritingPrototype, IGrosseSpecific
{
    [ParentDataField(typeof(AbstractPrototypeIdArraySerializer<GuideEntryPrototype>))]
    public string[]? Parents { get; private set; }

    [NeverPushInheritance]
    [AbstractDataField]
    public bool Abstract { get; private set; }

    [DataField]
    public bool IsGrosse { get; private set; }
}
