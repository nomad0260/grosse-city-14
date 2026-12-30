using System.Linq;
using Robust.Shared.Prototypes;

namespace Content.Shared.Random;

/// <summary>
/// Linter-friendly version of weightedRandom for Entity prototypes.
/// </summary>
[Prototype]
public sealed partial class WeightedRandomEntityPrototype : IWeightedRandomPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField("weights")]
    public Dictionary<EntProtoId, float> Weights { get; private set; } = new();

    Dictionary<string, float> IWeightedRandomPrototype.Weights =>
        Weights.ToDictionary(pair => pair.Key.Id, pair => pair.Value);
}
