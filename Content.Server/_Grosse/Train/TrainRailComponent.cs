namespace Content.Server._Grosse.Train;

/// <summary>
/// Marks a rail as a waypoint the train can travel onto.
/// An empty floor tile under this rail is still ground for the train.
/// </summary>
[RegisterComponent]
public sealed partial class TrainRailComponent : Component;
