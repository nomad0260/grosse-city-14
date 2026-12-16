namespace Content.Server._Grosse.Train;

/// <summary>
/// Rail where a train waits. While it waits the stop signals On, so a multitool can light lamps
/// or close a <see cref="TrainRailSignalComponent"/>. A linked button on Trigger sends the train on and signals Off.
/// </summary>
[RegisterComponent]
public sealed partial class TrainStopComponent : Component
{
    /// <summary>
    /// The consist was released and further cars may pass this tile until it is empty.
    /// </summary>
    public bool Departing;

    /// <summary>
    /// On has been sent for the train that is waiting here.
    /// </summary>
    public bool Announced;
}
