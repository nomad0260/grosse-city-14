using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Grosse.Train;

/// <summary>
/// Launches a sequence of <see cref="TrainCarComponent"/> prototypes along the rails, then waits and repeats.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class TrainSpawnerComponent : Component
{
    [DataField]
    public List<EntProtoId> Cars = new();

    [DataField]
    public Direction Direction = Direction.North;

    [DataField]
    public float Speed = 6f;

    /// <summary>
    /// Distance in tiles between car origins. The wait between spawns is this divided by <see cref="Speed"/>.
    /// </summary>
    [DataField]
    public float Spacing = 3.5f;

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(20);

    /// <summary>
    /// While false, no cars are launched and cars already launched by this spawner stay where they are.
    /// A linked button toggles this. A linked switch turns it on and off.
    /// </summary>
    [DataField]
    public bool Enabled = true;

    public int NextCar;

    /// <summary>
    /// Time left until the next launch, saved while <see cref="Enabled"/> is false.
    /// </summary>
    public TimeSpan? PauseRemaining;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    [AutoPausedField]
    public TimeSpan NextSpawn;
}
