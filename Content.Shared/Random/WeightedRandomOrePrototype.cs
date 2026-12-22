using System.Linq;
using Content.Shared.Mining;
using Robust.Shared.Prototypes;

namespace Content.Shared.Random;

/// <summary>
/// Linter-friendly version of weightedRandom for Ore prototypes.
/// </summary>
[Prototype]
public sealed partial class WeightedRandomOrePrototype : IWeightedRandomPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField("weights")]
    public Dictionary<ProtoId<OrePrototype>, float> Weights { get; private set; } = new();

    Dictionary<string, float> IWeightedRandomPrototype.Weights =>
        Weights.ToDictionary(pair => pair.Key.Id, pair => pair.Value);
}
