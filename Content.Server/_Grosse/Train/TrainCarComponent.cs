using System.Numerics;

namespace Content.Server._Grosse.Train;

/// <summary>
/// One car of a moving train. Follows <see cref="TrainRailComponent"/> tiles and crushes whatever it covers.
/// </summary>
[RegisterComponent]
public sealed partial class TrainCarComponent : Component
{
    [DataField]
    public Direction Direction = Direction.North;

    /// <summary>
    /// Tiles per second.
    /// </summary>
    [DataField]
    public float Speed = 6f;

    /// <summary>
    /// Added to <see cref="Direction"/> when facing the sprite.
    /// World rotation 0 is South, matching the vehicle sprites.
    /// </summary>
    [DataField]
    public Angle RotationOffset = Angle.Zero;

    /// <summary>
    /// Tile the car is currently moving toward. Null until the next waypoint is chosen.
    /// </summary>
    public Vector2i? NextTile;

    /// <summary>
    /// Tile the car arrived from. Not chosen again, so a corner turns instead of reversing.
    /// </summary>
    public Vector2i? PreviousTile;

    /// <summary>
    /// Arrival tile of the last z-level link. Ignored until the car leaves it, so a link on both
    /// sides of a portal cannot bounce the car back on the same spot.
    /// </summary>
    public Vector2i? SuppressZLinkTile;

    /// <summary>
    /// Spawner that launched this car. While that spawner is stopped, the car does not move.
    /// </summary>
    public EntityUid? Spawner;

    /// <summary>
    /// Stop this car is waiting at. Cleared when that stop receives a depart signal.
    /// </summary>
    public EntityUid? HeldStop;

    /// <summary>
    /// Stop tile this car was released from. Ignored until the car leaves it.
    /// </summary>
    public Vector2i? SuppressStopTile;
}
