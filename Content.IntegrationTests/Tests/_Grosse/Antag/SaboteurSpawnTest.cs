using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Grosse.ZLevels.Core;
using Content.Server._Grosse.ZLevels.Core.Components;
using Content.Server.Antag;
using Content.Server.Antag.Components;
using Content.Server.GameTicking;
using Content.Server.Mind;
using Content.Server.Roles;
using Content.Server.Spawners.Components;
using Content.Server.Station.Systems;
using Content.Shared.Antag;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.NukeOps;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Grosse.Antag;

[TestFixture]
public sealed class SaboteurSpawnTest : GameTest
{
    private const string SaboteurRule = "ResistanceSaboteur";
    private const string SaboteurAntag = "ResistanceSaboteur";
    private const string SaboteurMarker = "SaboteurAntagMarker";
    private const string SaboteurMindRole = "MindRoleSaboteur";
    private const string StationPrototype = "StandardNanotrasenStation";
    private const int BasementCount = 4;
    private const int GridSize = 4;

    private static readonly ProtoId<AntagSpecifierPrototype> SaboteurSpecifier = "ResistanceSaboteur";

    public override PoolSettings PoolSettings => new()
    {
        Dirty = true,
        DummyTicker = false,
        Connected = true,
        InLobby = true,
    };

    [Test]
    public async Task SaboteurSpawnsOnStationOrBasementMarker()
    {
        var pair = Pair;
        var server = pair.Server;
        var client = pair.Client;
        var entMan = server.EntMan;
        var ticker = server.System<GameTicker>();
        var mapSys = server.System<SharedMapSystem>();
        var xformSys = server.System<SharedTransformSystem>();
        var zLevels = server.System<GrosseZLevelsSystem>();
        var stationSys = server.System<StationSystem>();
        var mindSys = server.System<MindSystem>();
        var roleSys = server.System<RoleSystem>();

        Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.PreRoundLobby));
        Assert.That(client.AttachedEntity, Is.Null);

        await pair.SetAntagPreference(SaboteurAntag, true);

        var basements = new EntityUid[BasementCount];
        EntityUid stationGrid = default;

        await server.WaitPost(() =>
        {
            // Floor 0 is the station. One grid, same size as each basement.
            var stationMap = mapSys.CreateMap(out var stationMapId);
            var stationGridEnt = mapSys.CreateGridEntity(stationMapId);
            stationGrid = stationGridEnt;
            FillGrid(mapSys, stationGridEnt);

            var station = entMan.SpawnEntity(StationPrototype, MapCoordinates.Nullspace);
            stationSys.AddGridToStation(station, stationGrid);
            entMan.SpawnEntity(SaboteurMarker, new EntityCoordinates(stationGrid, new Vector2(0.5f, 0.5f)));

            // Floor -1 has four basement grids of the same size.
            var basementMap = mapSys.CreateMap(out var basementMapId);
            for (var i = 0; i < BasementCount; i++)
            {
                var grid = mapSys.CreateGridEntity(basementMapId);
                basements[i] = grid;
                xformSys.SetWorldPosition(grid, new Vector2(i * 32, 0));
                FillGrid(mapSys, grid);
                entMan.SpawnEntity(SaboteurMarker, new EntityCoordinates(grid, new Vector2(0.5f, 0.5f)));
            }

            var network = zLevels.CreateMapNetwork();
            Assert.That(zLevels.TryAddMapsIntoNetwork(network, new Dictionary<EntityUid, int>
            {
                [stationMap] = 0,
                [basementMap] = -1,
            }));

            var levels = entMan.EnsureComponent<GrosseStationZLevelsComponent>(station);
            levels.ZNetworkEntity = network.Owner;

            var rule = ticker.AddGameRule(SaboteurRule);
            var selection = entMan.GetComponent<AntagSelectionComponent>(rule);
            var specifier = server.ProtoMan.Index(SaboteurSpecifier);
            var seen = new HashSet<EntityUid>();
            for (var i = 0; i < 40; i++)
            {
                var ev = new AntagSelectLocationEvent((rule, selection), specifier);
                entMan.EventBus.RaiseLocalEvent(rule, ref ev);
                Assert.That(ev.Coordinates, Has.Count.EqualTo(1));
                Assert.That(mapSys.TryFindGridAt(ev.Coordinates[0], out var grid, out _), Is.True);
                seen.Add(grid);
            }

            Assert.That(seen, Is.EquivalentTo(basements.Append(stationGrid)));

            ticker.ToggleReadyAll(true);
            ticker.StartRound(force: true);
        });

        await pair.RunTicksSync(10);

        Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
        Assert.That(ticker.PlayerGameStatuses[client.User!.Value], Is.EqualTo(PlayerGameStatus.JoinedGame));

        var player = pair.Player!.AttachedEntity!.Value;
        Assert.That(entMan.EntityExists(player));

        var xform = entMan.GetComponent<TransformComponent>(player);
        Assert.That(xform.MapID, Is.Not.EqualTo(MapId.Nullspace));
        Assert.That(basements.Append(stationGrid), Does.Contain(xform.GridUid));

        Assert.That(entMan.HasComponent<NukeOperativeComponent>(player));

        Assert.That(mindSys.TryGetMind(player, out var mind, out var mindComp));
        Assert.That(roleSys.MindIsAntagonist(mind));
        var roles = mindComp!.MindRoleContainer.ContainedEntities
            .Select(role => entMan.GetComponent<MetaDataComponent>(role).EntityPrototype?.ID)
            .ToArray();
        Assert.That(roles, Does.Contain(SaboteurMindRole));
        Assert.That(roles, Does.Not.Contain("MindRoleJob"));
    }

    [Test]
    public async Task SaboteurWithoutMarkerUsesLateJoin()
    {
        var pair = Pair;
        var server = pair.Server;
        var entMan = server.EntMan;
        var ticker = server.System<GameTicker>();
        var mapSys = server.System<SharedMapSystem>();
        var xformSys = server.System<SharedTransformSystem>();
        var stationSys = server.System<StationSystem>();

        await server.WaitPost(() =>
        {
            var stationMapId = mapSys.CreateMap();
            var stationGrid = mapSys.CreateGridEntity(stationMapId);
            FillGrid(mapSys, stationGrid);

            var station = entMan.SpawnEntity(StationPrototype, MapCoordinates.Nullspace);
            stationSys.AddGridToStation(station, stationGrid);

            var lateJoin = entMan.SpawnEntity("SpawnPointLatejoin", new EntityCoordinates(stationGrid, new Vector2(2.5f, 0.5f)));
            var job = entMan.SpawnEntity("SpawnPointAnyJob", new EntityCoordinates(stationGrid, new Vector2(0.5f, 0.5f)));
            var lateJoinCoords = xformSys.GetMapCoordinates(lateJoin);
            var jobCoords = xformSys.GetMapCoordinates(job);

            var rule = ticker.AddGameRule(SaboteurRule);
            var selection = entMan.GetComponent<AntagSelectionComponent>(rule);
            var specifier = server.ProtoMan.Index(SaboteurSpecifier);
            for (var i = 0; i < 10; i++)
            {
                var ev = new AntagSelectLocationEvent((rule, selection), specifier);
                entMan.EventBus.RaiseLocalEvent(rule, ref ev);
                Assert.That(ev.Coordinates, Has.Count.EqualTo(1));
                Assert.That(ev.Coordinates[0], Is.EqualTo(lateJoinCoords));
                Assert.That(ev.Coordinates[0], Is.Not.EqualTo(jobCoords));
            }
        });
    }

    private static void FillGrid(SharedMapSystem mapSys, Entity<MapGridComponent> grid)
    {
        for (var x = 0; x < GridSize; x++)
        {
            for (var y = 0; y < GridSize; y++)
                mapSys.SetTile(grid, new Vector2i(x, y), new Tile(1));
        }
    }
}
