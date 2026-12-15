namespace Content.Server._Grosse.Train;

/// <summary>
/// Rail that warns when a train is close. Port On is signaled on approach and Off once the train has passed,
/// so a linked lamp can mark a crossing.
/// </summary>
[RegisterComponent]
public sealed partial class TrainCrossingComponent : Component
{
    /// <summary>
    /// How many tiles away a car still counts as approaching.
    /// </summary>
    [DataField]
    public int Approach = 4;

    /// <summary>
    /// On has been sent for the train that is currently near.
    /// </summary>
    public bool Announced;
}
