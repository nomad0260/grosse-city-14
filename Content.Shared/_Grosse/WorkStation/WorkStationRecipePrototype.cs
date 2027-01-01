using Content.Shared.FixedPoint;
using Content.Shared.Stacks;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Grosse.WorkStation;

[Prototype]
public sealed partial class WorkStationRecipePrototype : IPrototype
{
    [ViewVariables]
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// What is required to craft an item.
    /// Don’t create recipes that consist of the same ingredients!
    /// </summary>
    [IncludeDataField]
    public Ingredients Ingredients;

    /// <summary>
    /// The time required to create the item.
    /// </summary>
    [DataField]
    public TimeSpan DoAfter { get; private set; }

    /// <summary>
    /// What we should get when crafting
    /// </summary>
    [DataField]
    public Dictionary<EntProtoId, int> Result { get; private set; } = new();

    public int IngredientCount()
    {
        int n = 0;
        n += Ingredients.Prototypes.Count;
        n += Ingredients.Tags.Count;
        n += Ingredients.Stacks.Count;
        return n;
    }
}

/// <summary>
/// A data value representing ingredients for an recipe.
/// </summary>
[DataDefinition]
public partial record struct Ingredients
{
    public Ingredients(Dictionary<EntProtoId, int> prototypes,
        Dictionary<ProtoId<TagPrototype>, int> tags,
        Dictionary<ProtoId<StackPrototype>, int> stacks)
    {
        Prototypes = prototypes;
        Tags = tags;
        Stacks = stacks;
    }

    [DataField]
    public Dictionary<EntProtoId, int> Prototypes { get; private set; } = new();

    [DataField]
    public Dictionary<ProtoId<TagPrototype>, int> Tags { get; private set; } = new();

    [DataField]
    public Dictionary<ProtoId<StackPrototype>, int> Stacks { get; private set; } = new();
}
