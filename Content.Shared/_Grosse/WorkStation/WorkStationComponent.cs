using Content.Shared.DoAfter;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Grosse.WorkStation;

/// <summary>
/// Allows to craft items based on the ingredients in the container.
/// </summary>
[RegisterComponent]
public sealed partial class WorkStationComponent : Component
{
    [DataField(required: true)]
    public List<ProtoId<WorkStationRecipePrototype>> Recipes = [];

    public Container Storage = default!;

    [DataField]
    public LocId CraftFailedPopup = "craft-failed";

    /// <summary>
    /// A container in which the crafting ingredients will be stored and used.
    /// </summary>
    [DataField]
    public string ContainerId = "work_station_container";

    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public DoAfterId? DoAfter;
}
