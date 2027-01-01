using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Grosse.WorkStation;

[Serializable, NetSerializable]
public sealed partial class CraftCompleteEvent : SimpleDoAfterEvent
{
    public ProtoId<WorkStationRecipePrototype> Recipe;

    public CraftCompleteEvent(ProtoId<WorkStationRecipePrototype> recipe)
    {
        Recipe = recipe;
    }
}
