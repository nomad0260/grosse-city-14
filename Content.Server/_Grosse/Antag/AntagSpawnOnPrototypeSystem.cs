using Content.Server._Grosse.ZLevels.Core.Components;
using Content.Server.Antag.Components;
using Content.Server.GameTicking.Rules;
using Content.Server.Spawners.Components;
using Content.Server.Station.Components;
using Content.Shared._Grosse.ZLevels.Core.Components;
using Content.Shared.Station.Components;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Random;

namespace Content.Server.Antag;

/// <summary>
/// Supplies antag spawn coordinates from a random existing entity of a configured prototype.
/// Works for round-start selection and for rules that start during the round, because both ask
/// for a location through <see cref="AntagSelectLocationEvent"/>.
/// </summary>
public sealed partial class AntagSpawnOnPrototypeSystem : GameRuleSystem<AntagSpawnOnPrototypeComponent>
{
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AntagSpawnOnPrototypeComponent, AntagSelectLocationEvent>(OnSelectLocation);
    }

    private void OnSelectLocation(Entity<AntagSpawnOnPrototypeComponent> ent, ref AntagSelectLocationEvent args)
    {
        HashSet<EntityUid>? stations = null;
        if (ent.Comp.StationOnly)
        {
            stations = GetEligibleStations();
            if (stations.Count == 0)
            {
                Log.Warning($"No event-eligible station for {ToPrettyString(ent)} to spawn antags on {ent.Comp.Prototype}.");
                return;
            }
        }

        // Floors above and below the station. Markers on the station floor are handled separately.
        var levelGrids = stations != null ? GetStationLevelGrids(stations) : null;

        var candidates = FindPrototypeSpawns(ent.Comp.Prototype.Id, ent.Comp.StationOnly, stations, levelGrids);
        if (candidates.Count == 0)
        {
            // A map with no marker, including the empty test station, still has a latejoin point.
            candidates = FindLateJoinSpawns(ent.Comp.StationOnly, stations, levelGrids);
            if (candidates.Count == 0)
            {
                Log.Warning($"Found no entities of prototype {ent.Comp.Prototype} or latejoin spawn points for {ToPrettyString(ent)}.");
                return;
            }

            Log.Warning($"Found no entities of prototype {ent.Comp.Prototype} for {ToPrettyString(ent)}. Using a latejoin spawn point.");
        }

        args.Coordinates.Add(_transform.GetMapCoordinates(RobustRandom.Pick(candidates)));
    }

    private List<EntityUid> FindPrototypeSpawns(
        string prototypeId,
        bool stationOnly,
        HashSet<EntityUid>? stations,
        HashSet<EntityUid>? levelGrids)
    {
        var candidates = new List<EntityUid>();
        var query = EntityQueryEnumerator<MetaDataComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var meta, out var xform))
        {
            if (meta.EntityPrototype?.ID != prototypeId)
                continue;

            if (!IsValidSpawn(xform, stationOnly, stations, levelGrids))
                continue;

            candidates.Add(uid);
        }

        return candidates;
    }

    private List<EntityUid> FindLateJoinSpawns(
        bool stationOnly,
        HashSet<EntityUid>? stations,
        HashSet<EntityUid>? levelGrids)
    {
        var candidates = new List<EntityUid>();
        var query = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var spawn, out var xform))
        {
            if (spawn.SpawnType != SpawnPointType.LateJoin)
                continue;

            if (!IsValidSpawn(xform, stationOnly, stations, levelGrids))
                continue;

            candidates.Add(uid);
        }

        return candidates;
    }

    private HashSet<EntityUid> GetEligibleStations()
    {
        var stations = new HashSet<EntityUid>();
        var query = EntityQueryEnumerator<StationEventEligibleComponent>();
        while (query.MoveNext(out var uid, out _))
            stations.Add(uid);

        return stations;
    }

    private HashSet<EntityUid> GetStationLevelGrids(HashSet<EntityUid> stations)
    {
        var grids = new HashSet<EntityUid>();
        var maps = EntityQueryEnumerator<GrosseZMapComponent, MapComponent>();
        while (maps.MoveNext(out _, out var zMap, out var map))
        {
            // Depth 0 is the station floor. Its markers already count through station membership,
            // and asteroids on that map do not. A floor above or below is the same station:
            // every grid there can hold a marker, even several grids of the same size.
            if (zMap.Depth == 0 || !BelongsToStation(zMap, stations))
                continue;

            var query = EntityQueryEnumerator<MapGridComponent, TransformComponent>();
            while (query.MoveNext(out var uid, out _, out var xform))
            {
                if (xform.MapID == map.MapId)
                    grids.Add(uid);
            }
        }

        return grids;
    }

    private bool BelongsToStation(GrosseZMapComponent zMap, HashSet<EntityUid> stations)
    {
        foreach (var station in stations)
        {
            if (TryComp<GrosseStationZLevelsComponent>(station, out var levels)
                && levels.ZNetworkEntity == zMap.NetworkUid)
                return true;
        }

        return false;
    }

    private bool IsValidSpawn(TransformComponent xform, bool stationOnly, HashSet<EntityUid>? stations, HashSet<EntityUid>? levelGrids)
    {
        if (xform.MapID == MapId.Nullspace)
            return false;

        if (!stationOnly)
            return true;

        if (xform.GridUid is not { } grid)
            return false;

        // The spawn is the marker. Its grid counts when it is the station floor or a floor of that station.
        if (levelGrids?.Contains(grid) ?? false)
            return true;

        var station = CompOrNull<StationMemberComponent>(grid)?.Station ?? EntityUid.Invalid;
        return station != EntityUid.Invalid && stations!.Contains(station);
    }
}
