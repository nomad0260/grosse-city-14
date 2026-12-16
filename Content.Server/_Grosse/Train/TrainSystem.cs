using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Server._Grosse.ZLevels.Core;
using Content.Shared._Grosse.ZLevels.Core.Components;
using Content.Server.DeviceLinking.Systems;
using Content.Shared.Body;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.Gibbing;
using Content.Shared.Physics;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;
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
    [Dependency] private SharedJointSystem _joints = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    [Dependency] private EntityQuery<TrainCarComponent> _carQuery = default!;
    [Dependency] private EntityQuery<TrainRailComponent> _railQuery = default!;
    [Dependency] private EntityQuery<TrainStopComponent> _stopQuery = default!;
    [Dependency] private EntityQuery<TrainSpawnerComponent> _spawnerQuery = default!;
    [Dependency] private EntityQuery<TrainRailSignalComponent> _signalQuery = default!;
    [Dependency] private EntityQuery<TrainRailZLinkComponent> _zLinkQuery = default!;
    [Dependency] private EntityQuery<TransformComponent> _xformQuery = default!;
    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;
    [Dependency] private EntityQuery<MapComponent> _mapQuery = default!;
    [Dependency] private EntityQuery<JointComponent> _jointQuery = default!;
    [Dependency] private EntityQuery<GrosseZMapComponent> _zMapQuery = default!;
    [Dependency] private EntityQuery<BodyComponent> _bodyQuery = default!;
    [Dependency] private EntityQuery<FixturesComponent> _fixturesQuery = default!;
    [Dependency] private EntityQuery<FTLSmashImmuneComponent> _immuneQuery = default!;

    private readonly HashSet<EntityUid> _smashHits = new();
    private readonly HashSet<EntityUid> _smashImmune = new();

    private const float ArriveDistance = 0.05f;

    /// <summary>
    /// Cars on the same rail and heading, no farther apart than this, are joined when they appear.
    /// </summary>
    private const float CoupleRange = 5f;

    private enum RailChoice : byte
    {
        End,
        Wait,
        Move,
    }

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TrainCarComponent, ComponentShutdown>(OnCarShutdown);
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
        foreach (var ent in EntityQueryEnumerator<TrainSpawnerComponent>())
        {
            UpdateSpawner(ent);
        }

        foreach (var ent in EntityQueryEnumerator<TrainCarComponent>())
        {
            UpdateCar(ent, frameTime);
        }

        foreach (var ent in EntityQueryEnumerator<TrainStopComponent, TransformComponent>())
        {
            UpdateStop(ent);
        }

        foreach (var ent in EntityQueryEnumerator<TrainCrossingComponent, TransformComponent>())
        {
            UpdateCrossing(ent);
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
        Face((uid, car));
        RecordTrail(uid, car);
        TryCouple(uid, car);
    }

    private void OnCarShutdown(Entity<TrainCarComponent> ent, ref ComponentShutdown args)
    {
        Uncouple(ent, ent.Comp);
    }

    private void UpdateCar(Entity<TrainCarComponent> ent, float frameTime)
    {
        var (uid, car) = ent;
        if (TerminatingOrDeleted(ent))
            return;

        Smash(ent);

        // QueueDel does not remove the entity until the end of the tick.
        if (TerminatingOrDeleted(ent))
            return;

        if (!TryGrid(ent, out var grid))
        {
            // A follower that lost its grid must not take the locomotive with it.
            if (car.Ahead != null)
                QueueDel(ent);
            else
                EndConsist(ent);

            return;
        }

        var here = _map.WorldToTile(grid.Owner, grid.Comp, _transform.GetWorldPosition(ent));
        if (car.SuppressZLinkTile is { } suppressed && suppressed != here)
            car.SuppressZLinkTile = null;

        if (car.SuppressStopTile is { } releasedStop && releasedStop != here)
            car.SuppressStopTile = null;

        RecordTrail(uid, car);

        if (car.HeldStop is { } held)
        {
            if (TerminatingOrDeleted(held))
                car.HeldStop = null;
            else
                return;
        }

        if (car.Spawner is { } spawner && _spawnerQuery.TryComp(spawner, out var spawn) && !spawn.Enabled)
            return;

        TryCouple(uid, car);
        PrunePortals(car);
        if (car.Ahead != null)
        {
            Follow(uid, car, frameTime);
            return;
        }

        if (car.NextTile is not { } next)
        {
            if (TryPickNext(ent, grid, here) == RailChoice.End)
                EndConsist(ent);

            return;
        }

        var target = _map.GridTileToWorld(grid.Owner, grid.Comp, next).Position;
        var pos = _transform.GetWorldPosition(uid);
        var delta = target - pos;
        var distance = delta.Length();
        var step = Math.Max(car.Speed, 0f) * frameTime;

        if (distance > step && distance > ArriveDistance)
        {
            Face(ent);
            _transform.SetWorldPosition(ent, pos + delta / distance * step);
            return;
        }

        _transform.SetWorldPosition(uid, target);
        // The tile we were standing on may already have floored to the destination, so derive it from the heading.
        Arrive(ent, grid, next);
    }

    private void Arrive(
        Entity<TrainCarComponent> ent,
        Entity<MapGridComponent> grid,
        Vector2i arrivedTile)
    {
        var (uid, car) = ent;
        car.PreviousTile = arrivedTile - car.Direction.ToIntVec();
        car.NextTile = null;

        if (TryGetRail(grid, arrivedTile, out var rail) &&
            _zLinkQuery.TryComp(rail, out var link) &&
            car.SuppressZLinkTile != arrivedTile)
        {
            // The distance joint cannot exist on two maps. Drop it, then cross.
            DetachBehind(car);
            var fromMap = _xformQuery.GetComponent(uid).MapID;
            var portalPos = _transform.GetWorldPosition(uid);

            if (!_zLevels.TryMove(uid, link.Offset))
            {
                ReattachBehind(uid, car);
            }
            else
            {
                if (_xformQuery.TryComp(uid, out var movedXform))
                    RememberPortal(car, fromMap, movedXform.MapID, portalPos, link.Offset);

                Face(ent);

                if (!TryGrid(uid, out var movedGrid))
                {
                    EndConsist(ent);
                    return;
                }

                grid = movedGrid;
                arrivedTile = _map.WorldToTile(grid.Owner, grid.Comp, _transform.GetWorldPosition(ent));
                car.SuppressZLinkTile = arrivedTile;
            }
        }

        if (TerminatingOrDeleted(ent))
            return;

        if (TryGetRail(grid, arrivedTile, out var arrivedRail) &&
            _stopQuery.TryComp(arrivedRail, out var stop) &&
            !stop.Departing &&
            car.SuppressStopTile != arrivedTile)
        {
            HoldAtStop(ent, (arrivedRail, stop));
            return;
        }

        if (TryPickNext(ent, grid, arrivedTile) == RailChoice.End)
            EndConsist(ent);
    }

    /// <summary>
    /// The locomotive reached a wall or the end of the rails. Remove the coupled cars with it,
    /// otherwise they lose the leader and drive back toward a stale waypoint.
    /// </summary>
    private void EndConsist(Entity<TrainCarComponent> ent)
    {
        var cursor = ent.Owner;
        for (var guard = 0; guard < 16 && _carQuery.TryComp(cursor, out var car); guard++)
        {
            var next = car.Behind;
            QueueDel(cursor);
            if (next is not { } behind)
                break;

            cursor = behind;
        }
    }

    private void HoldAtStop(Entity<TrainCarComponent> car, Entity<TrainStopComponent> stop)
    {
        car.Comp.HeldStop = stop;
        car.Comp.NextTile = null;

        if (stop.Comp.Announced)
            return;

        stop.Comp.Announced = true;
        _links.InvokePort(stop, "On");
    }

    private void ReleaseStop(Entity<TrainStopComponent> stop)
    {
        stop.Comp.Announced = false;
        stop.Comp.Departing = true;
        _links.InvokePort(stop, "Off");

        foreach (var car in EntityQueryEnumerator<TrainCarComponent>())
        {
            if (car.Comp.HeldStop != stop.Owner)
                continue;

            car.Comp.HeldStop = null;
            car.Comp.NextTile = null;

            if (TryGrid(car, out var grid))
                car.Comp.SuppressStopTile = _map.WorldToTile(grid.Owner, grid.Comp, _transform.GetWorldPosition(car));
        }
    }

    private void UpdateStop(Entity<TrainStopComponent, TransformComponent> ent)
    {
        if (!ent.Comp1.Departing)
            return;

        if (!TryGrid(ent.Comp2, out var grid))
            return;

        var tile = _map.WorldToTile(grid.Owner, grid.Comp, _transform.GetWorldPosition(ent.Owner));
        if (!AnyCarOn(grid.Owner, tile))
            ent.Comp1.Departing = false;
    }

    private bool AnyCarOn(EntityUid gridUid, Vector2i tile)
    {
        foreach (var car in EntityQueryEnumerator<TrainCarComponent>())
        {
            if (!TryGrid(car, out var carGrid) || carGrid.Owner != gridUid)
                continue;

            if (_map.WorldToTile(carGrid.Owner, carGrid.Comp, _transform.GetWorldPosition(car)) == tile)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Picks the next rail in the current direction. A single sideways continuation turns the car.
    /// An impassable tile ahead, or no continuation, ends the path. A closed signal waits.
    /// </summary>
    private RailChoice TryPickNext(Entity<TrainCarComponent> ent, Entity<MapGridComponent> grid, Vector2i here)
    {
        var car = ent.Comp;
        var ahead = here + car.Direction.ToIntVec();
        if (HasRail(grid, ahead))
        {
            if (IsTileImpassable(grid, ahead))
                return RailChoice.End;

            if (IsSignalBlocked(grid, ahead))
                return RailChoice.Wait;

            car.NextTile = ahead;
            Face(ent);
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
            if (car.PreviousTile == tile || !HasRail(grid, tile) || IsTileImpassable(grid, tile))
                continue;

            if (IsSignalBlocked(grid, tile))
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
        Face(ent);
        return RailChoice.Move;
    }

    private bool IsSignalBlocked(Entity<MapGridComponent> grid, Vector2i tile)
    {
        return TryGetRail(grid, tile, out var rail) &&
               _signalQuery.TryComp(rail, out var signal) &&
               signal.Blocked;
    }

    private void Face(Entity<TrainCarComponent> ent)
    {
        _transform.SetWorldRotation(ent, ent.Comp.Direction.ToAngle() + ent.Comp.RotationOffset);
    }

    private bool TryGrid(EntityUid uid, out Entity<MapGridComponent> grid)
    {
        if (!_xformQuery.TryComp(uid, out var xform))
        {
            grid = default;
            return false;
        }

        return TryGrid(xform, out grid);
    }

    private bool TryGrid(TransformComponent xform, out Entity<MapGridComponent> grid)
    {
        if (xform.GridUid is { } gid && _gridQuery.TryComp(gid, out var onGrid))
        {
            grid = (gid, onGrid);
            return true;
        }

        if (_gridQuery.TryComp(xform.ParentUid, out onGrid))
        {
            grid = (xform.ParentUid, onGrid);
            return true;
        }

        grid = default;
        return false;
    }

    private bool HasRail(Entity<MapGridComponent> grid, Vector2i tile)
    {
        return TryGetRail(grid, tile, out _);
    }

    private bool TryGetRail(Entity<MapGridComponent> grid, Vector2i tile, out EntityUid rail)
    {
        var anchored = _map.GetAnchoredEntitiesEnumerator(grid.Owner, grid.Comp, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (uid is not { } entity || !_railQuery.HasComp(entity))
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
    private bool IsTileImpassable(Entity<MapGridComponent> grid, Vector2i tile)
    {
        var anchored = _map.GetAnchoredEntitiesEnumerator(grid.Owner, grid.Comp, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (uid is not { } entity)
                continue;

            if (_railQuery.HasComp(entity) || _carQuery.HasComp(entity))
                continue;

            if (IsImpassable(entity))
                return true;
        }

        return false;
    }

    private bool IsImpassable(EntityUid uid)
    {
        if (!_fixturesQuery.TryComp(uid, out var fixtures))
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
    private void Smash(Entity<TrainCarComponent> ent)
    {
        if (!_fixturesQuery.TryComp(ent, out var fixtures))
            return;

        if (!_xformQuery.TryComp(ent, out var xform))
            return;
        if (xform.MapUid == null)
            return;

        var (pos, rot) = _transform.GetWorldPositionRotation(ent);
        var physicsTransform = new Robust.Shared.Physics.Transform(pos, rot);

        _smashHits.Clear();
        _smashImmune.Clear();
        _smashImmune.Add(ent);

        foreach (var fixture in fixtures.Fixtures.Values)
        {
            var aabb = fixture.Shape.ComputeAABB(physicsTransform, 0);
            _lookup.GetEntitiesIntersecting(xform.MapID, aabb, _smashHits, LookupFlags.Uncontained);
        }

        foreach (var hit in _smashHits)
        {
            if (_smashImmune.Contains(hit) || TerminatingOrDeleted(hit))
                continue;

            if (_immuneQuery.HasComp(hit) ||
                _carQuery.HasComp(hit) ||
                _railQuery.HasComp(hit) ||
                _spawnerQuery.HasComp(hit) ||
                _mapQuery.HasComp(hit) ||
                _gridQuery.HasComp(hit) ||
                IsImpassable(hit))
                continue;

            if (_bodyQuery.HasComp(hit))
            {
                _smashImmune.UnionWith(_gibbing.Gib(hit));
                continue;
            }

            QueueDel(hit);
        }
    }

    private void UpdateCrossing(Entity<TrainCrossingComponent, TransformComponent> ent)
    {
        if (!TryGrid(ent.Comp2, out var grid))
            return;

        var tile = _map.WorldToTile(grid.Owner, grid.Comp, _transform.GetWorldPosition(ent.Owner));
        var near = AnyCarNear(grid, tile, ent.Comp1.Approach);
        if (near == ent.Comp1.Announced)
            return;

        ent.Comp1.Announced = near;
        _links.InvokePort(ent, near ? "On" : "Off");
    }

    private bool AnyCarNear(Entity<MapGridComponent> grid, Vector2i tile, int approach)
    {
        foreach (var car in EntityQueryEnumerator<TrainCarComponent, TransformComponent>())
        {
            if (!TryGrid(car.Comp2, out var carGrid) || carGrid.Owner != grid.Owner)
                continue;

            var carTile = _map.WorldToTile(carGrid.Owner, carGrid.Comp, _transform.GetWorldPosition(car.Owner));
            var distance = Math.Max(Math.Abs(carTile.X - tile.X), Math.Abs(carTile.Y - tile.Y));
            if (distance <= approach)
                return true;
        }

        return false;
    }

    private void RecordTrail(EntityUid uid, TrainCarComponent car)
    {
        var coords = _transform.GetMapCoordinates(uid);
        if (car.Trail.Count > 0)
        {
            var last = car.Trail[^1];
            if (last.MapId == coords.MapId && (last.Position - coords.Position).LengthSquared() < 0.02f)
                return;
        }

        car.Trail.Add(coords);

        var length = 0f;
        for (var i = car.Trail.Count - 1; i > 0; i--)
        {
            var a = car.Trail[i];
            var b = car.Trail[i - 1];
            if (a.MapId == b.MapId)
                length += (a.Position - b.Position).Length();

            if (length <= 8f)
                continue;

            car.Trail.RemoveRange(0, i);
            break;
        }
    }

    private void TryCouple(EntityUid uid, TrainCarComponent car)
    {
        if (car.Ahead != null && car.Behind != null)
            return;

        var xform = Transform(uid);
        var pos = _transform.GetWorldPosition(uid);
        var forward = car.Direction.ToVec();
        EntityUid? bestAhead = null;
        EntityUid? bestBehind = null;
        var bestAheadDist = CoupleRange;
        var bestBehindDist = CoupleRange;

        var cars = EntityQueryEnumerator<TrainCarComponent, TransformComponent>();
        while (cars.MoveNext(out var other, out var otherCar, out var otherXform))
        {
            if (other == uid || otherXform.MapID != xform.MapID || otherCar.Direction != car.Direction)
                continue;

            var delta = _transform.GetWorldPosition(other) - pos;
            var along = Vector2.Dot(delta, forward);
            var side = MathF.Abs(delta.X * forward.Y - delta.Y * forward.X);
            var dist = MathF.Abs(along);
            if (side > 0.8f || dist < 0.5f || dist > CoupleRange)
                continue;

            if (along > 0f && car.Ahead == null && otherCar.Behind == null && dist < bestAheadDist && !WouldCycle(other, uid))
            {
                bestAheadDist = dist;
                bestAhead = other;
            }
            else if (along < 0f && car.Behind == null && otherCar.Ahead == null && dist < bestBehindDist && !WouldCycle(uid, other))
            {
                bestBehindDist = dist;
                bestBehind = other;
            }
        }

        if (bestAhead is { } ahead && TryComp<TrainCarComponent>(ahead, out var front))
            Link(ahead, front, uid, car, bestAheadDist);

        if (bestBehind is { } behind && TryComp<TrainCarComponent>(behind, out var back) && car.Behind == null && back.Ahead == null)
            Link(uid, car, behind, back, bestBehindDist);
    }

    private bool WouldCycle(EntityUid ahead, EntityUid behind)
    {
        var cursor = ahead;
        for (var guard = 0; guard < 16; guard++)
        {
            if (!TryComp<TrainCarComponent>(cursor, out var car) || car.Ahead is not { } next)
                return false;

            if (next == behind)
                return true;

            cursor = next;
        }

        return true;
    }

    private void Link(EntityUid ahead, TrainCarComponent front, EntityUid behind, TrainCarComponent back, float gap)
    {
        front.Behind = behind;
        back.Ahead = ahead;
        back.Gap = gap;
        back.NextTile = null;
        back.CoupleJoint = $"train-{GetNetEntity(ahead)}-{GetNetEntity(behind)}";
        EnsureCoupleJoint(ahead, behind, back);
    }

    private void Follow(EntityUid uid, TrainCarComponent car, float frameTime)
    {
        if (car.Ahead is not { } ahead || TerminatingOrDeleted(ahead) || !_carQuery.TryComp(ahead, out var lead))
        {
            ClearAhead(uid, car);
            return;
        }

        var here = _transform.GetMapCoordinates(uid);
        if (TryPortalAhead(car, here.Position, lead, here.MapId, out var portal, out var offset))
        {
            // Stay on this map until the same spot the locomotive crossed, then change maps and couple again.
            if ((here.Position - portal).Length() > 0.35f)
                Step(uid, here.Position, portal, car.Speed, frameTime);
            else
            {
                _transform.SetWorldPosition(uid, portal);
                if (TryCross(uid, car, offset))
                    EnsureCoupleJoint(ahead, uid, car);
            }

            FaceAlongTrail(uid, car, ahead, lead);
            return;
        }

        if (!TryTargetBehind(ahead, lead, car.Gap, out var dest) || dest.MapId != here.MapId)
        {
            FaceAlongTrail(uid, car, ahead, lead);
            return;
        }

        EnsureCoupleJoint(ahead, uid, car);
        var step = Math.Max(car.Speed, 0f) * frameTime;
        // A straight step to the follow point cuts the corner and turns the car early.
        // Walk the leader's path instead, and take the heading of the segment now under the car.
        // A car that got bunched at a crossing waits; backing up to restore the gap stalls the consist.
        if (TryProject(ahead, lead, here, car.Gap, out var along, out var cross, out _) &&
            cross <= 1f &&
            TryStepOnTrail(ahead, lead, here, car.Gap, along, step, out var move, out var direction))
        {
            if ((move - here.Position).LengthSquared() >= 0.0004f)
                _transform.SetWorldPosition(uid, move);

            car.Direction = direction;
            Face((uid, car));
            return;
        }

        if (Vector2.Dot(dest.Position - here.Position, car.Direction.ToVec()) < -0.05f)
        {
            FaceAlongTrail(uid, car, ahead, lead);
            return;
        }

        Step(uid, here.Position, dest.Position, car.Speed, frameTime);
        FaceAlongTrail(uid, car, ahead, lead);
    }

    private void FaceAlongTrail(EntityUid uid, TrainCarComponent car, EntityUid leadUid, TrainCarComponent lead)
    {
        var here = _transform.GetMapCoordinates(uid);
        if (TryProject(leadUid, lead, here, car.Gap, out _, out var cross, out var direction) && cross <= 1f)
            car.Direction = direction;

        Face((uid, car));
    }

    /// <summary>
    /// Moves toward the follow point along the leader's path, not in a straight line that cuts the bend.
    /// </summary>
    private bool TryStepOnTrail(
        EntityUid leadUid,
        TrainCarComponent lead,
        MapCoordinates here,
        float gap,
        float along,
        float step,
        out Vector2 move,
        out Direction direction)
    {
        move = here.Position;
        direction = default;
        var newAlong = along;
        // Only catch up. Closing a gap by reversing fights the locomotive and stops a long consist.
        if (along > gap + 0.02f)
            newAlong = along - MathF.Min(along - gap, step);

        if (!TryPointAlongTrail(leadUid, lead, newAlong, out var dest, out var travel) || dest.MapId != here.MapId)
            return false;

        // Heading belongs to the rail under the car. The step ahead may already be past the bend.
        if (TryPointAlongTrail(leadUid, lead, along, out var under, out var underTravel) && under.MapId == here.MapId)
            travel = underTravel;

        var delta = dest.Position - here.Position;
        var distance = delta.Length();
        move = distance <= step || distance < 0.02f ? dest.Position : here.Position + delta / distance * step;
        direction = Cardinal(travel);
        return true;
    }

    /// <summary>
    /// Where this car sits on the leader's path. <paramref name="along"/> is the distance behind the leader,
    /// measured the same way as <see cref="TryPointAlongTrail"/>.
    /// </summary>
    private bool TryProject(
        EntityUid leadUid,
        TrainCarComponent lead,
        MapCoordinates here,
        float gap,
        out float along,
        out float cross,
        out Direction direction)
    {
        along = 0f;
        cross = float.MaxValue;
        direction = default;
        var trail = lead.Trail;
        if (trail.Count == 0)
            return false;

        var newer = _transform.GetMapCoordinates(leadUid);
        var traveled = 0f;
        var bestScore = float.MaxValue;
        var found = false;
        Vector2 bestTravel = default;

        for (var i = trail.Count - 1; i >= 0; i--)
        {
            var older = trail[i];
            if (newer.MapId != older.MapId)
            {
                newer = older;
                continue;
            }

            var travel = newer.Position - older.Position;
            var lengthSq = travel.LengthSquared();
            if (lengthSq < 0.0001f)
            {
                newer = older;
                continue;
            }

            var length = MathF.Sqrt(lengthSq);
            if (newer.MapId == here.MapId)
            {
                var t = Math.Clamp(Vector2.Dot(here.Position - older.Position, travel) / lengthSq, 0f, 1f);
                var closest = older.Position + travel * t;
                var off = (here.Position - closest).Length();
                var alongAt = traveled + (1f - t) * length;
                var score = off + MathF.Abs(alongAt - gap) * 0.05f;
                if (score < bestScore)
                {
                    bestScore = score;
                    cross = off;
                    along = alongAt;
                    bestTravel = travel;
                    found = true;
                }
            }

            traveled += length;
            newer = older;
        }

        if (!found)
            return false;

        direction = Cardinal(bestTravel);
        return true;
    }

    private static Direction Cardinal(Vector2 delta)
    {
        if (MathF.Abs(delta.X) >= MathF.Abs(delta.Y))
            return delta.X >= 0f ? Direction.East : Direction.West;

        return delta.Y >= 0f ? Direction.North : Direction.South;
    }

    private bool TryTargetBehind(EntityUid leadUid, TrainCarComponent lead, float gap, out MapCoordinates dest)
    {
        return TryPointAlongTrail(leadUid, lead, gap, out dest, out _);
    }

    private bool TryPointAlongTrail(
        EntityUid leadUid,
        TrainCarComponent lead,
        float distance,
        out MapCoordinates dest,
        out Vector2 travel)
    {
        var prev = _transform.GetMapCoordinates(leadUid);
        var remaining = distance;
        travel = default;
        for (var i = lead.Trail.Count - 1; i >= 0; i--)
        {
            var point = lead.Trail[i];
            if (point.MapId != prev.MapId)
            {
                prev = point;
                continue;
            }

            var segment = prev.Position - point.Position;
            var length = segment.Length();
            if (length >= remaining && length > 0.001f)
            {
                dest = new MapCoordinates(prev.Position - segment * (remaining / length), prev.MapId);
                travel = segment;
                return true;
            }

            remaining -= length;
            prev = point;
        }

        dest = default;
        return false;
    }

    private void Step(EntityUid uid, Vector2 pos, Vector2 target, float speed, float frameTime)
    {
        var delta = target - pos;
        var distance = delta.Length();
        if (distance < 0.02f)
            return;

        var step = Math.Max(speed, 0f) * frameTime;
        _transform.SetWorldPosition(uid, distance <= step ? target : pos + delta / distance * step);
    }

    private bool TryPortalAhead(
        TrainCarComponent self,
        Vector2 here,
        TrainCarComponent lead,
        MapId from,
        out Vector2 portal,
        out int offset)
    {
        var forward = self.Direction.ToVec();
        var cursor = lead;
        for (var guard = 0; guard < 16; guard++)
        {
            foreach (var entry in cursor.Portals)
            {
                if (entry.From != from)
                    continue;

                // This crossing is already behind the car. Walking to it would pull the consist back
                // while a later car still needs the portal kept.
                if (Vector2.Dot(entry.Position - here, forward) < -0.35f)
                    continue;

                portal = entry.Position;
                offset = entry.Offset;
                return true;
            }

            if (cursor.Ahead is not { } next || !_carQuery.TryComp(next, out cursor))
                break;
        }

        portal = default;
        offset = 0;
        return false;
    }

    private void RememberPortal(TrainCarComponent car, MapId from, MapId to, Vector2 position, int offset)
    {
        if (from == to)
            return;

        foreach (var portal in car.Portals)
        {
            if (portal.From == from && portal.To == to && (portal.Position - position).LengthSquared() < 0.25f)
                return;
        }

        car.Portals.Add(new TrainPortal(from, to, position, offset));
    }

    /// <summary>
    /// The car behind copies a crossing when it takes it. Until then this car keeps the portal,
    /// even if the tunnel is already empty: the tail of a long consist may not have entered yet.
    /// </summary>
    private void PrunePortals(TrainCarComponent car)
    {
        if (car.Behind is not { } behind || !_carQuery.TryComp(behind, out var back))
            return;

        car.Portals.RemoveAll(portal => HasPortal(back, portal));
    }

    private static bool HasPortal(TrainCarComponent car, TrainPortal portal)
    {
        foreach (var entry in car.Portals)
        {
            if (entry.From == portal.From &&
                entry.To == portal.To &&
                entry.Offset == portal.Offset &&
                (entry.Position - portal.Position).LengthSquared() < 0.25f)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Drops the joint before a map change. The link between cars stays; only the physics joint is removed.
    /// </summary>
    private void DetachBehind(TrainCarComponent car)
    {
        if (car.Behind is { } behind)
            RemoveCoupleJoint(behind);
    }

    private void ReattachBehind(EntityUid uid, TrainCarComponent car)
    {
        if (car.Behind is { } behind && _carQuery.TryComp(behind, out var back))
            EnsureCoupleJoint(uid, behind, back);
    }

    private bool TryCross(EntityUid uid, TrainCarComponent car, int offset)
    {
        var fromMap = _xformQuery.GetComponent(uid).MapID;
        var portalPos = _transform.GetWorldPosition(uid);
        RemoveCoupleJoint(uid);
        if (!_zLevels.TryMove(uid, offset))
        {
            if (car.Ahead is { } ahead)
                EnsureCoupleJoint(ahead, uid, car);

            return false;
        }

        if (_xformQuery.TryComp(uid, out var moved))
            RememberPortal(car, fromMap, moved.MapID, portalPos, offset);

        if (TryGrid(uid, out var grid))
            car.SuppressZLinkTile = _map.WorldToTile(grid.Owner, grid.Comp, _transform.GetWorldPosition(uid));

        return true;
    }

    private void EnsureCoupleJoint(EntityUid ahead, EntityUid behind, TrainCarComponent back)
    {
        if (back.CoupleJoint == null)
            return;

        if (Transform(ahead).MapID != Transform(behind).MapID)
        {
            RemoveCoupleJoint(behind);
            return;
        }

        if (TryComp<JointComponent>(behind, out var joints) && joints.GetJoints.ContainsKey(back.CoupleJoint))
            return;

        var joint = _joints.CreateDistanceJoint(ahead, behind, id: back.CoupleJoint);
        joint.CollideConnected = false;
        // Slack rope. A fixed length, or a rope pulled taut at exactly the couple gap, locks the
        // locomotive: followers only catch up once they fall behind, and the joint cancels that step.
        joint.MaxLength = Math.Max(joint.Length, Math.Max(back.Gap, 0.5f) + 2f);
        joint.MinLength = 0.05f;
    }

    private void RemoveCoupleJoint(EntityUid behind)
    {
        if (!TryComp<TrainCarComponent>(behind, out var car) || car.CoupleJoint == null)
            return;

        _joints.RemoveJoint(behind, car.CoupleJoint);
    }

    private void ClearAhead(EntityUid uid, TrainCarComponent car)
    {
        if (car.Ahead is { } ahead && _carQuery.TryComp(ahead, out var front))
        {
            if (front.Behind == uid)
                front.Behind = null;

            if (front.Portals.Count > 0)
                car.Portals.AddRange(front.Portals);
        }

        RemoveCoupleJoint(uid);
        car.Ahead = null;
        car.CoupleJoint = null;
        car.NextTile = null;
    }

    private void Uncouple(EntityUid uid, TrainCarComponent car)
    {
        ClearAhead(uid, car);

        if (car.Behind is not { } behind || !TryComp<TrainCarComponent>(behind, out var back) || back.Ahead != uid)
            return;

        RemoveCoupleJoint(behind);
        if (car.Portals.Count > 0)
            back.Portals.AddRange(car.Portals);

        back.Ahead = null;
        back.CoupleJoint = null;
        back.NextTile = null;
        car.Behind = null;
    }
}
