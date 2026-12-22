namespace Content.Server._Grosse.Train;

/// <summary>
/// Rail the train will not enter while <see cref="Blocked"/> is set.
/// Sink On closes the path, sink Off opens it. A stop's On and Off ports link to these by default.
/// </summary>
[RegisterComponent]
public sealed partial class TrainRailSignalComponent : Component
{
    /// <summary>
    /// Closed path. Unlinked signals stay open so a plain rail loop is unchanged.
    /// </summary>
    public bool Blocked;
}
