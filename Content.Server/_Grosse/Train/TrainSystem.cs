using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Server._Grosse.ZLevels.Core;
using Content.Server.DeviceLinking.Systems;
using Content.Shared.Body;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.Gibbing;
using Content.Shared.Physics;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Grosse.Train;

/// <summary>
/// Moves train cars along rail waypoints, including z-level links, and smashes whatever they cover.
/// </summary>
public sealed partial class TrainSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private GibbingSystem _gibbing = default!;
    [Dependency] private GrosseZLevelsSystem _zLevels = default!;
    [Dependency] private DeviceLinkSystem _links = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    [Dependency] private EntityQuery<BodyComponent> _bodyQuery = default!;
    [Dependency] private EntityQuery<FixturesComponent> _fixturesQuery = default!;
    [Dependency] private EntityQuery<FTLSmashImmuneComponent> _immuneQuery = default!;

    private readonly HashSet<EntityUid> _smashHits = new();
    private readonly HashSet<EntityUid> _smashImmune = new();

    private const float ArriveDistance = 0.05f;

    private enum RailChoice : byte
    {
        End,
        Wait,
        Move,
    }

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TrainSpawnerComponent, ComponentInit>(OnSpawnerInit);
        SubscribeLocalEvent<TrainSpawnerComponent, MapInitEvent>(OnSpawnerMapInit);
        SubscribeLocalEvent<TrainSpawnerComponent, SignalReceivedEvent>(OnSpawnerSignal);
        SubscribeLocalEvent<TrainStopComponent, ComponentInit>(OnStopInit);
        SubscribeLocalEvent<TrainStopComponent, SignalReceivedEvent>(OnStopSignal);
        SubscribeLocalEvent<TrainRailSignalComponent, ComponentInit>(OnSignalInit);
        SubscribeLocalEvent<TrainRailSignalComponent, SignalReceivedEvent>(OnSignalReceived);
    }

    private void OnSpawnerInit(Entity<TrainSpawnerComponent> ent, ref ComponentInit args)
    {
        _links.EnsureSinkPorts(ent, "Toggle", "On", "Off");
    }

    private void OnStopInit(Entity<TrainStopComponent> ent, ref ComponentInit args)
    {
        _links.EnsureSourcePorts(ent, "On", "Off");
        _links.EnsureSinkPorts(ent, "Trigger");
    }

    private void OnSignalInit(Entity<TrainRailSignalComponent> ent, ref ComponentInit args)
    {
        _links.EnsureSinkPorts(ent, "On", "Off");
    }

    private void OnSpawnerSignal(Entity<TrainSpawnerComponent> ent, ref SignalReceivedEvent args)
    {
        if (args.Port == "Toggle")
            SetEnabled(ent, !ent.Comp.Enabled, launchIfIdle: true);
        else if (args.Port == "On")
            SetEnabled(ent, true, launchIfIdle: true);
        else if (args.Port == "Off")
            SetEnabled(ent, false, launchIfIdle: false);
    }

    private void OnStopSignal(Entity<TrainStopComponent> ent, ref SignalReceivedEvent args)
    {
        if (args.Port == "Trigger")
            ReleaseStop(ent);
    }

    private void OnSignalReceived(Entity<TrainRailSignalComponent> ent, ref SignalReceivedEvent args)
    {
        if (args.Port == "On")
            ent.Comp.Blocked = true;
        else if (args.Port == "Off")
            ent.Comp.Blocked = false;
    }

    /// <summary>
    /// Stops or resumes this spawner's consist. Starting between consists launches the next one immediately,
    /// so a button does not wait out the cooldown.
    /// </summary>
    private void SetEnabled(Entity<TrainSpawnerComponent> ent, bool running, bool launchIfIdle)
    {
        if (ent.Comp.Enabled == running)
            return;

        if (!running)
        {
            var remain = ent.Comp.NextSpawn - _timing.CurTime;
            ent.Comp.PauseRemaining = remain < TimeSpan.Zero ? TimeSpan.Zero : remain;
        }
        else if (launchIfIdle && ent.Comp.NextCar == 0)
        {
            ent.Comp.NextSpawn = _timing.CurTime;
            ent.Comp.PauseRemaining = null;
        }
        else if (ent.Comp.PauseRemaining is { } remain)
        {
            ent.Comp.NextSpawn = _timing.CurTime + remain;
            ent.Comp.PauseRemaining = null;
        }

        ent.Comp.Enabled = running;
    }

    private void OnSpawnerMapInit(Entity<TrainSpawnerComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextSpawn = _timing.CurTime;
        ent.Comp.NextCar = 0;
    }

    public override void Update(float frameTime)
    {
        var spawners = EntityQueryEnumerator<TrainSpawnerComponent>();
        while (spawners.MoveNext(out var uid, out var comp))
        {
            UpdateSpawner((uid, comp));
        }

        var cars = EntityQueryEnumerator<TrainCarComponent>();
        while (cars.MoveNext(out var uid, out var comp))
        {
            UpdateCar(uid, comp, frameTime);
        }

        var stops = EntityQueryEnumerator<TrainStopComponent, TransformComponent>();
        while (stops.MoveNext(out var uid, out var stop, out var xform))
        {
            UpdateStop(uid, stop, xform);
        }
    }

    private void UpdateSpawner(Entity<TrainSpawnerComponent> ent)
    {
        if (!ent.Comp.Enabled || ent.Comp.Cars.Count == 0 || _timing.CurTime < ent.Comp.NextSpawn)
            return;

        var index = ent.Comp.NextCar;
        if (index < 0 || index >= ent.Comp.Cars.Count)
            index = 0;

        SpawnCar(ent, ent.Comp.Cars[index]);
        index++;

        if (index >= ent.Comp.Cars.Count)
        {
            ent.Comp.NextCar = 0;
            ent.Comp.NextSpawn = _timing.CurTime + ent.Comp.Cooldown;
            return;
        }

        ent.Comp.NextCar = index;
        var speed = Math.Max(ent.Comp.Speed, 0.01f);
        ent.Comp.NextSpawn = _timing.CurTime + TimeSpan.FromSeconds(ent.Comp.Spacing / speed);
    }

    private void SpawnCar(Entity<TrainSpawnerComponent> spawner, EntProtoId proto)
    {
        var uid = Spawn(proto, Transform(spawner).Coordinates);
        var car = EnsureComp<TrainCarComponent>(uid);
        car.Direction = spawner.Comp.Direction;
        car.Speed = spawner.Comp.Speed;
        car.Spawner = spawner;
        car.NextTile = null;
        car.PreviousTile = null;
        car.SuppressZLinkTile = null;
        Face(uid, car);
    }

    private void UpdateCar(EntityUid uid, TrainCarComponent car, float frameTime)
    {
        if (Deleted(uid))
            return;

        Smash(uid);

        if (Deleted(uid))
            return;

        if (!TryGrid(Transform(uid), out var gridUid, out var grid))
        {
            QueueDel(uid);
            return;
        }

        var here = _map.WorldToTile(gridUid, grid, _transform.GetWorldPosition(uid));
        if (car.SuppressZLinkTile is { } suppressed && suppressed != here)
            car.SuppressZLinkTile = null;

        if (car.SuppressStopTile is { } releasedStop && releasedStop != here)
            car.SuppressStopTile = null;

        if (car.HeldStop is { } held)
        {
            if (!Exists(held))
                car.HeldStop = null;
            else
                return;
        }

        if (car.Spawner is { } spawner && TryComp<TrainSpawnerComponent>(spawner, out var spawn) && !spawn.Enabled)
            return;

        if (car.NextTile is not { } next)
        {
            if (TryPickNext(uid, car, gridUid, grid, here) == RailChoice.End)
                QueueDel(uid);

            return;
        }

        var target = _map.GridTileToWorld(gridUid, grid, next).Position;
        var pos = _transform.GetWorldPosition(uid);
        var delta = target - pos;
        var distance = delta.Length();
        var step = Math.Max(car.Speed, 0f) * frameTime;

        if (distance > step && distance > ArriveDistance)
        {
            Face(uid, car);
            _transform.SetWorldPosition(uid, pos + delta / distance * step);
            return;
        }

        _transform.SetWorldPosition(uid, target);
        // The tile we were standing on may already have floored to the destination, so derive it from the heading.
        Arrive(uid, car, gridUid, grid, next);
    }

    private void Arrive(
        EntityUid uid,
        TrainCarComponent car,
        EntityUid gridUid,
        MapGridComponent grid,
        Vector2i arrivedTile)
    {
        car.PreviousTile = arrivedTile - car.Direction.ToIntVec();
        car.NextTile = null;

        if (TryGetRail(gridUid, grid, arrivedTile, out var rail) &&
            TryComp<TrainRailZLinkComponent>(rail, out var link) &&
            car.SuppressZLinkTile != arrivedTile &&
            _zLevels.TryMove(uid, link.Offset))
        {
            Face(uid, car);

            if (!TryGrid(Transform(uid), out var movedGrid, out var movedGridComp))
            {
                QueueDel(uid);
                return;
            }

            gridUid = movedGrid;
            grid = movedGridComp;
            arrivedTile = _map.WorldToTile(gridUid, grid, _transform.GetWorldPosition(uid));
            car.SuppressZLinkTile = arrivedTile;
        }

        if (Deleted(uid))
            return;

        if (TryGetRail(gridUid, grid, arrivedTile, out var arrivedRail) &&
            TryComp<TrainStopComponent>(arrivedRail, out var stop) &&
            !stop.Departing &&
            car.SuppressStopTile != arrivedTile)
        {
            HoldAtStop(car, arrivedRail, stop);
            return;
        }

        if (TryPickNext(uid, car, gridUid, grid, arrivedTile) == RailChoice.End)
            QueueDel(uid);
    }

    private void HoldAtStop(TrainCarComponent car, EntityUid stopUid, TrainStopComponent stop)
    {
        car.HeldStop = stopUid;
        car.NextTile = null;

        if (stop.Announced)
            return;

        stop.Announced = true;
        _links.InvokePort(stopUid, "On");
    }

    private void ReleaseStop(Entity<TrainStopComponent> stop)
    {
        stop.Comp.Announced = false;
        stop.Comp.Departing = true;
        _links.InvokePort(stop, "Off");

        var cars = EntityQueryEnumerator<TrainCarComponent, TransformComponent>();
        while (cars.MoveNext(out var uid, out var car, out var xform))
        {
            if (car.HeldStop != stop.Owner)
                continue;

            car.HeldStop = null;
            car.NextTile = null;

            if (TryGrid(xform, out var gridUid, out var grid))
                car.SuppressStopTile = _map.WorldToTile(gridUid, grid, _transform.GetWorldPosition(uid));
        }
    }

    private void UpdateStop(EntityUid uid, TrainStopComponent stop, TransformComponent xform)
    {
        if (!stop.Departing)
            return;

        if (!TryGrid(xform, out var gridUid, out var grid))
            return;

        var tile = _map.WorldToTile(gridUid, grid, _transform.GetWorldPosition(uid));
        if (!AnyCarOn(gridUid, tile))
            stop.Departing = false;
    }

    private bool AnyCarOn(EntityUid gridUid, Vector2i tile)
    {
        var cars = EntityQueryEnumerator<TrainCarComponent, TransformComponent>();
        while (cars.MoveNext(out var uid, out _, out var xform))
        {
            if (!TryGrid(xform, out var carGrid, out var grid) || carGrid != gridUid)
                continue;

            if (_map.WorldToTile(carGrid, grid, _transform.GetWorldPosition(uid)) == tile)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Picks the next rail in the current direction. A single sideways continuation turns the car.
    /// An impassable tile ahead, or no continuation, ends the path. A closed signal waits.
    /// </summary>
    private RailChoice TryPickNext(
        EntityUid uid,
        TrainCarComponent car,
        EntityUid gridUid,
        MapGridComponent grid,
        Vector2i here)
    {
        var ahead = here + car.Direction.ToIntVec();
        if (HasRail(gridUid, grid, ahead))
        {
            if (IsTileImpassable(gridUid, grid, ahead))
                return RailChoice.End;

            if (IsSignalBlocked(gridUid, grid, ahead))
                return RailChoice.Wait;

            car.NextTile = ahead;
            Face(uid, car);
            return RailChoice.Move;
        }

        var clockwise = car.Direction.GetClockwise90Degrees();
        var counter = clockwise.GetOpposite();
        Vector2i? side = null;
        var sideCount = 0;
        var blockedSide = false;
        Direction sideDir = default;

        foreach (var dir in new[] { clockwise, counter })
        {
            var tile = here + dir.ToIntVec();
            if (car.PreviousTile == tile || !HasRail(gridUid, grid, tile) || IsTileImpassable(gridUid, grid, tile))
                continue;

            if (IsSignalBlocked(gridUid, grid, tile))
            {
                blockedSide = true;
                continue;
            }

            sideCount++;
            side = tile;
            sideDir = dir;
        }

        if (sideCount != 1 || side is not { } next)
            return blockedSide && sideCount == 0 ? RailChoice.Wait : RailChoice.End;

        car.Direction = sideDir;
        car.NextTile = next;
        Face(uid, car);
        return RailChoice.Move;
    }

    private bool IsSignalBlocked(EntityUid gridUid, MapGridComponent grid, Vector2i tile)
    {
        return TryGetRail(gridUid, grid, tile, out var rail) &&
               TryComp<TrainRailSignalComponent>(rail, out var signal) &&
               signal.Blocked;
    }

    private void Face(EntityUid uid, TrainCarComponent car)
    {
        _transform.SetWorldRotation(uid, car.Direction.ToAngle() + car.RotationOffset);
    }

    private bool TryGrid(
        TransformComponent xform,
        out EntityUid gridUid,
        [NotNullWhen(true)] out MapGridComponent? grid)
    {
        if (xform.GridUid is { } gid && TryComp(gid, out grid))
        {
            gridUid = gid;
            return true;
        }

        if (TryComp(xform.ParentUid, out grid))
        {
            gridUid = xform.ParentUid;
            return true;
        }

        gridUid = EntityUid.Invalid;
        return false;
    }

    private bool HasRail(EntityUid gridUid, MapGridComponent grid, Vector2i tile)
    {
        return TryGetRail(gridUid, grid, tile, out _);
    }

    private bool TryGetRail(EntityUid gridUid, MapGridComponent grid, Vector2i tile, out EntityUid rail)
    {
        var anchored = _map.GetAnchoredEntitiesEnumerator(gridUid, grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (uid is not { } entity || !HasComp<TrainRailComponent>(entity))
                continue;

            rail = entity;
            return true;
        }

        rail = EntityUid.Invalid;
        return false;
    }

    /// <summary>
    /// A rail on an empty floor tile is still a waypoint. Only an anchored impassable fixture,
    /// such as a wall, blocks the tile. The train itself and the rails do not.
    /// </summary>
    private bool IsTileImpassable(EntityUid gridUid, MapGridComponent grid, Vector2i tile)
    {
        var anchored = _map.GetAnchoredEntitiesEnumerator(gridUid, grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (uid is not { } entity)
                continue;

            if (HasComp<TrainRailComponent>(entity) || HasComp<TrainCarComponent>(entity))
                continue;

            if (IsImpassable(entity))
                return true;
        }

        return false;
    }

    private bool IsImpassable(EntityUid uid)
    {
        if (!_fixturesQuery.TryGetComponent(uid, out var fixtures))
            return false;

        foreach (var fixture in fixtures.Fixtures.Values)
        {
            if ((fixture.CollisionLayer & (int) CollisionGroup.Impassable) != 0)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Same split as shuttle FTL smash: immune entities are ignored, bodies are gibbed,
    /// and everything else under the car is deleted. Rails, other cars and walls are kept.
    /// </summary>
    private void Smash(EntityUid uid)
    {
        if (!_fixturesQuery.TryGetComponent(uid, out var fixtures))
            return;

        var xform = Transform(uid);
        if (xform.MapUid == null)
            return;

        var (pos, rot) = _transform.GetWorldPositionRotation(uid);
        var physicsTransform = new Robust.Shared.Physics.Transform(pos, rot);

        _smashHits.Clear();
        _smashImmune.Clear();
        _smashImmune.Add(uid);

        foreach (var fixture in fixtures.Fixtures.Values)
        {
            var aabb = fixture.Shape.ComputeAABB(physicsTransform, 0);
            _lookup.GetEntitiesIntersecting(xform.MapID, aabb, _smashHits, LookupFlags.Uncontained);
        }

        foreach (var hit in _smashHits)
        {
            if (_smashImmune.Contains(hit) || Deleted(hit))
                continue;

            if (_immuneQuery.HasComponent(hit) ||
                HasComp<TrainCarComponent>(hit) ||
                HasComp<TrainRailComponent>(hit) ||
                HasComp<TrainSpawnerComponent>(hit) ||
                HasComp<MapComponent>(hit) ||
                HasComp<MapGridComponent>(hit) ||
                IsImpassable(hit))
                continue;

            if (_bodyQuery.HasComponent(hit))
            {
                _smashImmune.UnionWith(_gibbing.Gib(hit));
                continue;
            }

            QueueDel(hit);
        }
    }
}
