using Robust.Shared.Serialization;

namespace Content.Shared._Grosse.Cars;

/// <summary>
/// Optional open-seat settings for a <see cref="GrosseCarComponent"/>.
/// Defaults match the closed cars: two skid tracks, hidden crew, both hands occupied, no shooting from the seat.
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public sealed partial class GrosseCarRideConfig
{
    /// <summary>
    /// How many drift decals to place. 1 draws a single motorcycle track.
    /// </summary>
    [DataField]
    public int DriftTracks = 2;

    /// <summary>
    /// Half the distance between a pair of tire tracks. Ignored when <see cref="DriftTracks"/> is 1.
    /// </summary>
    [DataField]
    public float DriftTrackHalfWidth = 0.8f;

    /// <summary>
    /// RSI state drawn above the rider. Empty leaves every sprite layer on the hull.
    /// </summary>
    [DataField]
    public string CoverLayer = string.Empty;

    /// <summary>
    /// Keep the rider's local rotation at zero so they face the same way as the vehicle.
    /// </summary>
    [DataField]
    public bool LockRiderRotation;

    /// <summary>
    /// How many driver hands the vehicle occupies. 0 occupies every hand.
    /// </summary>
    [DataField]
    public int OccupiedHands;

    /// <summary>
    /// Allow the rider to attack while seated in the vehicle container.
    /// </summary>
    [DataField]
    public bool AllowAttack;
}
