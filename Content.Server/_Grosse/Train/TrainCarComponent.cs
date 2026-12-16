using System.Numerics;
using Robust.Shared.Map;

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
    /// The train sheet stores side views in the south/north frames and the front and rear in east/west,
    /// one turn off from the engine order. World rotation 0 is South.
    /// </summary>
    [DataField]
    public Angle RotationOffset = Angle.FromDegrees(90);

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

    /// <summary>
    /// Car further along <see cref="Direction"/>. Null on the locomotive that picks the path.
    /// </summary>
    public EntityUid? Ahead;

    /// <summary>
    /// Car coupled behind this one. It follows instead of driving onto the same tile.
    /// </summary>
    public EntityUid? Behind;

    /// <summary>
    /// Distance to <see cref="Ahead"/> kept after the cars are joined.
    /// </summary>
    public float Gap;

    /// <summary>
    /// Id of the distance joint tying this car to <see cref="Ahead"/>.
    /// </summary>
    public string? CoupleJoint;

    /// <summary>
    /// Recent positions, newest last. The car behind follows a point <see cref="Gap"/> back along this path.
    /// </summary>
    public List<MapCoordinates> Trail = new();

    /// <summary>
    /// Z-level crossings this car has taken. The car behind walks to <see cref="TrainPortal.Position"/>
    /// on <see cref="TrainPortal.From"/> and only then changes map. Kept until that car records the same
    /// crossing, so a consist longer than the tunnel can still follow it out. The joint is not kept across that gap.
    /// </summary>
    public List<TrainPortal> Portals = new();
}

/// <summary>
/// A map change the locomotive already made. Coupled cars cross at the same spot, with the same offset.
/// </summary>
public readonly record struct TrainPortal(MapId From, MapId To, Vector2 Position, int Offset);
