using Content.Server.Antag.Components;
using Content.Server.GameTicking.Rules;
using Content.Server.Station.Components;
using Content.Shared.Station.Components;
using Robust.Shared.Map;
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

        var candidates = new List<EntityUid>();
        var query = EntityQueryEnumerator<MetaDataComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var meta, out var xform))
        {
            if (meta.EntityPrototype?.ID != ent.Comp.Prototype.Id)
                continue;

            if (!IsValidSpawn(xform, ent.Comp.StationOnly, stations))
                continue;

            candidates.Add(uid);
        }

        if (candidates.Count == 0)
        {
            Log.Warning($"Found no entities of prototype {ent.Comp.Prototype} for {ToPrettyString(ent)}.");
            return;
        }

        args.Coordinates.Add(_transform.GetMapCoordinates(RobustRandom.Pick(candidates)));
    }

    private HashSet<EntityUid> GetEligibleStations()
    {
        var stations = new HashSet<EntityUid>();
        var query = EntityQueryEnumerator<StationEventEligibleComponent>();
        while (query.MoveNext(out var uid, out _))
            stations.Add(uid);

        return stations;
    }

    private bool IsValidSpawn(TransformComponent xform, bool stationOnly, HashSet<EntityUid>? stations)
    {
        if (xform.MapID == MapId.Nullspace)
            return false;

        if (!stationOnly)
            return true;

        if (xform.GridUid is not { } grid)
            return false;

        var station = CompOrNull<StationMemberComponent>(grid)?.Station ?? EntityUid.Invalid;
        return station != EntityUid.Invalid && stations!.Contains(station);
    }
}
