namespace Content.Server._Grosse.Train;

/// <summary>
/// Rail waypoint that moves a train to another z-level at the same world coordinates.
/// Negative offset goes down (into the metro), positive offset comes back up.
/// </summary>
[RegisterComponent]
public sealed partial class TrainRailZLinkComponent : Component
{
    [DataField]
    public int Offset = -1;
}
