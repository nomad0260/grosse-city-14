using Content.Server.Antag;
using Robust.Shared.Prototypes;

namespace Content.Server.Antag.Components;

/// <summary>
/// Picks a random existing entity of <see cref="Prototype"/> and reports its coordinates
/// from <see cref="AntagSelectLocationEvent"/>.
/// Requires <see cref="AntagSelectionComponent"/>.
/// </summary>
[RegisterComponent, Access(typeof(AntagSpawnOnPrototypeSystem))]
public sealed partial class AntagSpawnOnPrototypeComponent : Component
{
    /// <summary>
    /// Entity prototype to spawn antags on. Match is exact, not by parent.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Prototype;

    /// <summary>
    /// When true, only markers on the station are used.
    /// The station floor counts, and so does every floor above or below it:
    /// each grid there can hold a marker, including several grids of the same size.
    /// Asteroids on the station map do not.
    /// If no such marker exists, a latejoin spawn point is used instead.
    /// When false, any matching entity outside nullspace is used, including maps loaded by another rule.
    /// </summary>
    [DataField]
    public bool StationOnly = true;
}
