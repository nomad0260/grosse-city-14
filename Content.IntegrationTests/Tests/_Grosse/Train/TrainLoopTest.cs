#nullable enable
using System.Collections.Generic;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Grosse.Train;
using Content.Server._Grosse.ZLevels.Core;
using Content.Server.DeviceLinking.Systems;
using Content.Server.Power.Components;
using Content.Shared._Grosse.ZLevels.Core.Components;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.Light;
using Content.Shared.Light.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Physics;

namespace Content.IntegrationTests.Tests._Grosse.Train;

[TestFixture]
[TestOf(typeof(TrainSystem))]
public sealed class TrainLoopTest : GameTest
{
    private const string RailId = "TrainRailMetalC17";
    private const string RailDownId = "TrainRailZDownC17";
    private const string RailUpId = "TrainRailZUpC17";
    private const string LocomotiveId = "TrainCarLocomotiveC17";
    private const float TestSpeed = 8f;

    private static readonly Vector2i[] FlatRing =
    {
        new(0, 0), new(1, 0), new(2, 0),
        new(2, 1),
        new(2, 2), new(1, 2), new(0, 2),
        new(0, 1),
    };

    private static readonly Vector2i[] SurfaceLoop =
    {
        new(0, 0), new(1, 0), new(2, 0),
        new(2, 1), new(1, 1), new(0, 1),
    };

    private static readonly Vector2i[] MetroLoop =
    {
        new(2, 0), new(3, 0), new(3, 1), new(2, 1),
    };

    public override PoolSettings PoolSettings => new() { Connected = false, DummyTicker = false };

    [Test]
    public async Task TrainCompletesFlatRailLoop()
    {
        var server = Server;
        var entMan = server.EntMan;
        var mapSys = server.System<SharedMapSystem>();
        var xformSys = server.System<SharedTransformSystem>();

        EntityUid map = default;
        MapGridComponent grid = null!;
        EntityUid car = default;

        await server.WaitAssertion(() =>
        {
            map = mapSys.CreateMap(out _);
            grid = entMan.EnsureComponent<MapGridComponent>(map);
            foreach (var tile in FlatRing)
            {
                mapSys.SetTile(map, grid, tile, new Tile(1));
                SpawnRail(entMan, mapSys, map, grid, tile, RailId);
            }
        });

        await RunTicksSync(1);

        await server.WaitAssertion(() =>
        {
            foreach (var tile in FlatRing)
                Assert.That(HasAnchoredRail(entMan, mapSys, map, grid, tile), Is.True, $"Rail missing at {tile}");

            car = SpawnLocomotive(entMan, mapSys, xformSys, map, grid, new Vector2i(0, 0), Direction.East);
        });

        var samples = await Drive(car, 200);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.Deleted(car), Is.False, "Train was deleted on a closed rail loop");

            var ring = new HashSet<Vector2i>(FlatRing);
            var visited = new HashSet<Vector2i>();
            var leftStart = false;
            var returned = false;
            var start = new Vector2i(0, 0);

            foreach (var sample in samples)
            {
                Assert.That(sample.Map, Is.EqualTo(map));
                Assert.That(ring, Does.Contain(sample.Tile), $"Train left the rails at {sample.Tile}");
                visited.Add(sample.Tile);

                if (sample.Tile != start)
                    leftStart = true;
                else if (leftStart)
                    returned = true;
            }

            Assert.That(visited, Is.EquivalentTo(ring));
            Assert.That(returned, Is.True, "Train did not return to the start of the loop");
        });
    }

    [Test]
    public async Task TrainCompletesZLevelRailLoop()
    {
        var server = Server;
        var entMan = server.EntMan;
        var mapSys = server.System<SharedMapSystem>();
        var xformSys = server.System<SharedTransformSystem>();
        var zLevels = server.System<GrosseZLevelsSystem>();

        EntityUid surface = default;
        EntityUid metro = default;
        MapGridComponent surfaceGrid = null!;
        MapGridComponent metroGrid = null!;
        EntityUid car = default;
        var holeStayed = false;
        var hole = new Vector2i(3, 0);

        await server.WaitAssertion(() =>
        {
            surface = mapSys.CreateMap(out _);
            metro = mapSys.CreateMap(out _);
            surfaceGrid = entMan.EnsureComponent<MapGridComponent>(surface);
            metroGrid = entMan.EnsureComponent<MapGridComponent>(metro);

            foreach (var tile in SurfaceLoop)
                mapSys.SetTile(surface, surfaceGrid, tile, new Tile(1));

            foreach (var tile in MetroLoop)
                mapSys.SetTile(metro, metroGrid, tile, new Tile(1));

            Assert.That(zLevels.TryAddMapsIntoNetwork(zLevels.CreateMapNetwork(), new Dictionary<EntityUid, int>
            {
                [metro] = -1,
                [surface] = 0,
            }));

            SpawnRail(entMan, mapSys, surface, surfaceGrid, new Vector2i(0, 0), RailId);
            SpawnRail(entMan, mapSys, surface, surfaceGrid, new Vector2i(1, 0), RailId);
            SpawnRail(entMan, mapSys, surface, surfaceGrid, new Vector2i(2, 0), RailDownId);
            SpawnRail(entMan, mapSys, surface, surfaceGrid, new Vector2i(2, 1), RailId);
            SpawnRail(entMan, mapSys, surface, surfaceGrid, new Vector2i(1, 1), RailId);
            SpawnRail(entMan, mapSys, surface, surfaceGrid, new Vector2i(0, 1), RailId);

            SpawnRail(entMan, mapSys, metro, metroGrid, new Vector2i(2, 0), RailId);
            SpawnRail(entMan, mapSys, metro, metroGrid, hole, RailId);
            SpawnRail(entMan, mapSys, metro, metroGrid, new Vector2i(3, 1), RailId);
            SpawnRail(entMan, mapSys, metro, metroGrid, new Vector2i(2, 1), RailUpId);
        });

        await RunTicksSync(1);

        await server.WaitAssertion(() =>
        {
            mapSys.SetTile(metro, metroGrid, hole, Tile.Empty);
        });

        await RunTicksSync(1);

        await server.WaitAssertion(() =>
        {
            holeStayed = HasAnchoredRail(entMan, mapSys, metro, metroGrid, hole);
            if (holeStayed)
                return;

            // An empty tile that drops the anchored rail cannot be the hole case. Put the floor back
            // so the loop itself can still be driven.
            mapSys.SetTile(metro, metroGrid, hole, new Tile(1));
            if (!HasAnchoredRail(entMan, mapSys, metro, metroGrid, hole))
                SpawnRail(entMan, mapSys, metro, metroGrid, hole, RailId);
        });

        await RunTicksSync(1);

        await server.WaitAssertion(() =>
        {
            Assert.That(HasAnchoredRail(entMan, mapSys, metro, metroGrid, hole), Is.True);
            car = SpawnLocomotive(entMan, mapSys, xformSys, surface, surfaceGrid, new Vector2i(0, 0), Direction.East);
        });

        var samples = await Drive(car, 240);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.Deleted(car), Is.False, "Train was deleted on a z-level rail loop");

            var surfaceTiles = new HashSet<Vector2i>(SurfaceLoop);
            var metroTiles = new HashSet<Vector2i>(MetroLoop);
            var seenSurface = new HashSet<Vector2i>();
            var seenMetro = new HashSet<Vector2i>();
            var changes = new List<(Vector2i Tile, EntityUid From, EntityUid To)>();
            EntityUid? lastMap = null;
            var visitedMetro = false;
            var returned = false;

            foreach (var sample in samples)
            {
                if (sample.Map == surface)
                {
                    Assert.That(surfaceTiles, Does.Contain(sample.Tile), $"Train left the surface rails at {sample.Tile}");
                    seenSurface.Add(sample.Tile);
                }
                else if (sample.Map == metro)
                {
                    Assert.That(metroTiles, Does.Contain(sample.Tile), $"Train left the metro rails at {sample.Tile}");
                    seenMetro.Add(sample.Tile);
                    visitedMetro = true;
                }
                else
                {
                    Assert.Fail($"Train changed to an unexpected map at {sample.Tile}");
                }

                if (sample.Tile == hole)
                    Assert.That(sample.Map, Is.EqualTo(metro), "Empty floor under a rail dropped the train off the metro");

                if (visitedMetro && sample.Map == surface && sample.Tile == new Vector2i(0, 0))
                    returned = true;

                if (lastMap != null && lastMap != sample.Map)
                    changes.Add((sample.Tile, lastMap.Value, sample.Map));

                lastMap = sample.Map;
            }

            Assert.That(seenSurface, Is.EquivalentTo(surfaceTiles));
            Assert.That(seenMetro, Is.EquivalentTo(metroTiles));
            Assert.That(returned, Is.True, "Train did not return to the surface start after the metro");
            Assert.That(changes.Count, Is.GreaterThanOrEqualTo(2));

            for (var i = 0; i < changes.Count; i++)
            {
                if (i % 2 == 0)
                {
                    Assert.That(changes[i].Tile, Is.EqualTo(new Vector2i(2, 0)));
                    Assert.That(changes[i].From, Is.EqualTo(surface));
                    Assert.That(changes[i].To, Is.EqualTo(metro));
                }
                else
                {
                    Assert.That(changes[i].Tile, Is.EqualTo(new Vector2i(2, 1)));
                    Assert.That(changes[i].From, Is.EqualTo(metro));
                    Assert.That(changes[i].To, Is.EqualTo(surface));
                }
            }

            if (holeStayed)
            {
                Assert.That(mapSys.TryGetTileRef(metro, metroGrid, hole, out var tileRef), Is.True);
                Assert.That(tileRef.Tile.IsEmpty, Is.True);
                Assert.That(seenMetro, Does.Contain(hole));
            }
        });
    }

    [Test]
    public async Task ConsistCrossesDownAndUpWithoutACrossMapJoint()
    {
        var server = Server;
        var entMan = server.EntMan;
        var mapSys = server.System<SharedMapSystem>();
        var xformSys = server.System<SharedTransformSystem>();
        var zLevels = server.System<GrosseZLevelsSystem>();

        EntityUid surface = default;
        EntityUid metro = default;
        MapGridComponent surfaceGrid = null!;
        MapGridComponent metroGrid = null!;
        EntityUid tail = default;
        EntityUid middle = default;
        EntityUid lead = default;

        await server.WaitAssertion(() =>
        {
            surface = mapSys.CreateMap(out _);
            metro = mapSys.CreateMap(out _);
            surfaceGrid = entMan.EnsureComponent<MapGridComponent>(surface);
            metroGrid = entMan.EnsureComponent<MapGridComponent>(metro);

            for (var y = 0; y <= 6; y++)
            {
                var tile = new Vector2i(0, y);
                mapSys.SetTile(surface, surfaceGrid, tile, new Tile(1));
                SpawnRail(entMan, mapSys, surface, surfaceGrid, tile, y == 6 ? RailDownId : RailId);
            }

            for (var y = 12; y <= 30; y++)
            {
                var tile = new Vector2i(0, y);
                mapSys.SetTile(surface, surfaceGrid, tile, new Tile(1));
                SpawnRail(entMan, mapSys, surface, surfaceGrid, tile, RailId);
            }

            for (var y = 6; y <= 12; y++)
            {
                var tile = new Vector2i(0, y);
                mapSys.SetTile(metro, metroGrid, tile, new Tile(1));
                SpawnRail(entMan, mapSys, metro, metroGrid, tile, y == 12 ? RailUpId : RailId);
            }

            Assert.That(zLevels.TryAddMapsIntoNetwork(zLevels.CreateMapNetwork(), new Dictionary<EntityUid, int>
            {
                [metro] = -1,
                [surface] = 0,
            }));
        });

        await RunTicksSync(1);

        await server.WaitAssertion(() =>
        {
            tail = SpawnLocomotive(entMan, mapSys, xformSys, surface, surfaceGrid, new Vector2i(0, 0), Direction.North);
            middle = SpawnLocomotive(entMan, mapSys, xformSys, surface, surfaceGrid, new Vector2i(0, 1), Direction.North);
            lead = SpawnLocomotive(entMan, mapSys, xformSys, surface, surfaceGrid, new Vector2i(0, 2), Direction.North);
        });

        var cars = new[] { tail, middle, lead };
        var sawMetro = new bool[3];
        var maxY = new float[3];
        var haveMax = new bool[3];
        var returned = new bool[3];
        var allBack = false;

        for (var tick = 0; tick < 180 && !allBack; tick++)
        {
            await RunTicksSync(1);
            await server.WaitAssertion(() =>
            {
                allBack = true;
                for (var i = 0; i < cars.Length; i++)
                {
                    Assert.That(entMan.Deleted(cars[i]), Is.False, "Вагон состава удалился на переходе между этажами");
                    Assert.That(HasCrossMapJoint(entMan, cars[i]), Is.False, "Joint остался между вагонами на разных картах");

                    var xform = entMan.GetComponent<TransformComponent>(cars[i]);
                    var y = xformSys.GetWorldPosition(xform).Y;
                    if (!haveMax[i])
                    {
                        maxY[i] = y;
                        haveMax[i] = true;
                    }

                    Assert.That(y, Is.GreaterThanOrEqualTo(maxY[i] - 0.5f), "Вагон отскочил назад");
                    if (y > maxY[i])
                        maxY[i] = y;

                    if (xform.MapUid == metro)
                        sawMetro[i] = true;

                    if (xform.MapUid == surface && y >= 12f)
                        returned[i] = true;
                    else
                        allBack = false;
                }
            });
        }

        await server.WaitAssertion(() =>
        {
            Assert.That(sawMetro, Is.All.True, "Не каждый вагон спустился в метро");
            Assert.That(returned, Is.All.True, "Не каждый вагон поднялся обратно");
            Assert.That(entMan.GetComponent<TrainCarComponent>(tail).Ahead, Is.Not.Null);
            Assert.That(SameMapJoint(entMan, tail), Is.True, "На новом этаже вагоны не сцепились заново");
        });
    }

    [Test]
    public async Task LongConsistCrossesDownAndUpWithoutACrossMapJoint()
    {
        const int carCount = 6;
        const int downY = 8;
        const int upY = 11;
        const int endY = 36;

        var server = Server;
        var entMan = server.EntMan;
        var mapSys = server.System<SharedMapSystem>();
        var xformSys = server.System<SharedTransformSystem>();
        var zLevels = server.System<GrosseZLevelsSystem>();

        EntityUid surface = default;
        EntityUid metro = default;
        MapGridComponent surfaceGrid = null!;
        MapGridComponent metroGrid = null!;
        var cars = new EntityUid[carCount];
        var downWorld = 0f;
        var upWorld = 0f;

        await server.WaitAssertion(() =>
        {
            surface = mapSys.CreateMap(out _);
            metro = mapSys.CreateMap(out _);
            surfaceGrid = entMan.EnsureComponent<MapGridComponent>(surface);
            metroGrid = entMan.EnsureComponent<MapGridComponent>(metro);

            for (var y = 0; y <= downY; y++)
            {
                var tile = new Vector2i(0, y);
                mapSys.SetTile(surface, surfaceGrid, tile, new Tile(1));
                SpawnRail(entMan, mapSys, surface, surfaceGrid, tile, y == downY ? RailDownId : RailId);
            }

            for (var y = upY; y <= endY; y++)
            {
                var tile = new Vector2i(0, y);
                mapSys.SetTile(surface, surfaceGrid, tile, new Tile(1));
                SpawnRail(entMan, mapSys, surface, surfaceGrid, tile, RailId);
            }

            for (var y = downY; y <= upY; y++)
            {
                var tile = new Vector2i(0, y);
                mapSys.SetTile(metro, metroGrid, tile, new Tile(1));
                SpawnRail(entMan, mapSys, metro, metroGrid, tile, y == upY ? RailUpId : RailId);
            }

            Assert.That(zLevels.TryAddMapsIntoNetwork(zLevels.CreateMapNetwork(), new Dictionary<EntityUid, int>
            {
                [metro] = -1,
                [surface] = 0,
            }));

            downWorld = mapSys.GridTileToWorld(surface, surfaceGrid, new Vector2i(0, downY)).Position.Y;
            upWorld = mapSys.GridTileToWorld(surface, surfaceGrid, new Vector2i(0, upY)).Position.Y;

            for (var i = 0; i < carCount; i++)
                cars[i] = SpawnLocomotive(entMan, mapSys, xformSys, surface, surfaceGrid, new Vector2i(0, i), Direction.North);
        });

        await RunTicksSync(1);

        await server.WaitAssertion(() =>
        {
            for (var i = 0; i < carCount - 1; i++)
            {
                var car = entMan.GetComponent<TrainCarComponent>(cars[i]);
                Assert.That(car.Ahead, Is.EqualTo(cars[i + 1]), $"Вагон {i} не сцепился со следующим");
                Assert.That(entMan.GetComponent<TrainCarComponent>(cars[i + 1]).Behind, Is.EqualTo(cars[i]));
            }

            Assert.That(entMan.GetComponent<TrainCarComponent>(cars[^1]).Ahead, Is.Null);
        });

        var sawMetro = new bool[carCount];
        var maxY = new float[carCount];
        var haveMax = new bool[carCount];
        var returned = new bool[carCount];
        var straddled = false;
        var allBack = false;

        for (var tick = 0; tick < 300 && !allBack; tick++)
        {
            await RunTicksSync(1);
            await server.WaitAssertion(() =>
            {
                allBack = true;
                var onApproach = false;
                var inMetro = false;
                var onReturn = false;
                var y = new float[carCount];

                for (var i = 0; i < carCount; i++)
                {
                    Assert.That(entMan.Deleted(cars[i]), Is.False, "Вагон длинного состава удалился на переходе между этажами");
                    Assert.That(HasCrossMapJoint(entMan, cars[i]), Is.False, "Joint остался между вагонами на разных картах");

                    var car = entMan.GetComponent<TrainCarComponent>(cars[i]);
                    if (i < carCount - 1)
                    {
                        Assert.That(car.Ahead, Is.EqualTo(cars[i + 1]), "Длинный состав перецепился на переходе");
                        Assert.That(entMan.GetComponent<TrainCarComponent>(cars[i + 1]).Behind, Is.EqualTo(cars[i]));
                    }
                    else
                    {
                        Assert.That(car.Ahead, Is.Null);
                    }

                    var xform = entMan.GetComponent<TransformComponent>(cars[i]);
                    y[i] = xformSys.GetWorldPosition(xform).Y;
                    if (!haveMax[i])
                    {
                        maxY[i] = y[i];
                        haveMax[i] = true;
                    }

                    Assert.That(y[i], Is.GreaterThanOrEqualTo(maxY[i] - 0.5f), "Вагон отскочил назад");
                    if (y[i] > maxY[i])
                        maxY[i] = y[i];

                    Assert.That(car.Direction, Is.EqualTo(Direction.North), "Вагон развернулся на переходе между этажами");

                    if (xform.MapUid == metro)
                    {
                        sawMetro[i] = true;
                        inMetro = true;
                    }
                    else if (xform.MapUid == surface && y[i] < downWorld - 0.2f)
                    {
                        onApproach = true;
                    }
                    else if (xform.MapUid == surface && y[i] >= upWorld - 0.2f)
                    {
                        returned[i] = true;
                        onReturn = true;
                    }

                    if (xform.MapUid != surface || y[i] < upWorld - 0.2f)
                        allBack = false;
                }

                for (var i = 0; i < carCount - 1; i++)
                    Assert.That(y[i], Is.LessThanOrEqualTo(y[i + 1] + 0.6f), "Хвост обогнал вагон впереди");

                if (onApproach && inMetro && onReturn)
                    straddled = true;
            });
        }

        await server.WaitAssertion(() =>
        {
            Assert.That(sawMetro, Is.All.True, "Не каждый вагон длинного состава спустился в метро");
            Assert.That(returned, Is.All.True, "Не каждый вагон длинного состава поднялся обратно");
            Assert.That(straddled, Is.True, "Состав не растянулся через оба перехода сразу");

            for (var i = 0; i < carCount - 1; i++)
            {
                Assert.That(entMan.GetComponent<TrainCarComponent>(cars[i]).Ahead, Is.EqualTo(cars[i + 1]));
                Assert.That(SameMapJoint(entMan, cars[i]), Is.True, "На новом этаже длинный состав не сцепился заново");
            }
        });
    }

    [Test]
    public async Task ConsistIsRemovedAtTheEndOfTheRails()
    {
        var server = Server;
        var entMan = server.EntMan;
        var mapSys = server.System<SharedMapSystem>();
        var xformSys = server.System<SharedTransformSystem>();

        EntityUid map = default;
        MapGridComponent grid = null!;
        EntityUid tail = default;
        EntityUid middle = default;
        EntityUid lead = default;

        await server.WaitAssertion(() =>
        {
            map = mapSys.CreateMap(out _);
            grid = entMan.EnsureComponent<MapGridComponent>(map);
            for (var y = 0; y <= 4; y++)
            {
                var tile = new Vector2i(0, y);
                mapSys.SetTile(map, grid, tile, new Tile(1));
                SpawnRail(entMan, mapSys, map, grid, tile, RailId);
            }
        });

        await RunTicksSync(1);

        await server.WaitAssertion(() =>
        {
            tail = SpawnLocomotive(entMan, mapSys, xformSys, map, grid, new Vector2i(0, 0), Direction.North);
            middle = SpawnLocomotive(entMan, mapSys, xformSys, map, grid, new Vector2i(0, 1), Direction.North);
            lead = SpawnLocomotive(entMan, mapSys, xformSys, map, grid, new Vector2i(0, 2), Direction.North);
        });

        await RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.GetComponent<TrainCarComponent>(tail).Ahead, Is.EqualTo(middle));
            Assert.That(entMan.GetComponent<TrainCarComponent>(middle).Ahead, Is.EqualTo(lead));
        });

        var cars = new[] { tail, middle, lead };
        var startY = new[] { 0f, 1f, 2f };
        var alive = true;

        for (var tick = 0; tick < 80 && alive; tick++)
        {
            await RunTicksSync(1);
            alive = false;
            await server.WaitAssertion(() =>
            {
                for (var i = 0; i < cars.Length; i++)
                {
                    if (entMan.Deleted(cars[i]))
                        continue;

                    alive = true;
                    var y = xformSys.GetWorldPosition(entMan.GetComponent<TransformComponent>(cars[i])).Y;
                    Assert.That(y, Is.GreaterThanOrEqualTo(startY[i] - 0.2f), "Хвост состава поехал назад после тупика");
                }
            });
        }

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.Deleted(tail), Is.True, "В тупике удалилась только голова состава");
            Assert.That(entMan.Deleted(middle), Is.True, "В тупике удалилась только голова состава");
            Assert.That(entMan.Deleted(lead), Is.True, "В тупике удалилась только голова состава");
        });
    }

    [Test]
    public async Task CrossingLampLightsAsTheTrainApproaches()
    {
        var server = Server;
        var entMan = server.EntMan;
        var mapSys = server.System<SharedMapSystem>();
        var xformSys = server.System<SharedTransformSystem>();
        var links = server.System<DeviceLinkSystem>();
        var lights = server.System<SharedPoweredLightSystem>();
        var appearance = server.System<SharedAppearanceSystem>();

        EntityUid map = default;
        MapGridComponent grid = null!;
        EntityUid crossing = default;
        EntityUid lamp = default;
        EntityUid car = default;
        var crossingTile = new Vector2i(6, 0);

        await server.WaitAssertion(() =>
        {
            map = mapSys.CreateMap(out _);
            grid = entMan.EnsureComponent<MapGridComponent>(map);
            for (var x = 0; x <= 10; x++)
            {
                var tile = new Vector2i(x, 0);
                mapSys.SetTile(map, grid, tile, new Tile(1));
                if (tile != crossingTile)
                    SpawnRail(entMan, mapSys, map, grid, tile, RailId);
            }

            mapSys.SetTile(map, grid, new Vector2i(6, 2), new Tile(1));
            crossing = entMan.SpawnEntity("TrainCrossingC17", mapSys.GridTileToLocal(map, grid, crossingTile));
            lamp = entMan.SpawnEntity("Poweredlight", mapSys.GridTileToLocal(map, grid, new Vector2i(6, 2)));
            entMan.GetComponent<ApcPowerReceiverComponent>(lamp).NeedsPower = false;
            lights.SetState(lamp, false);
            links.SaveLinks(null, crossing, lamp, [("On", "On"), ("Off", "Off")]);
            car = SpawnLocomotive(entMan, mapSys, xformSys, map, grid, Vector2i.Zero, Direction.East);
        });

        await RunTicksSync(3);

        await server.WaitAssertion(() =>
        {
            Assert.That(LampIsOn(appearance, lamp), Is.False);
            var xform = entMan.GetComponent<TransformComponent>(car);
            var tile = mapSys.WorldToTile(map, grid, xformSys.GetWorldPosition(xform));
            Assert.That(Math.Abs(tile.X - crossingTile.X), Is.GreaterThan(4));
        });

        var lit = false;
        for (var i = 0; i < 40; i++)
        {
            await RunTicksSync(1);
            await server.WaitAssertion(() =>
            {
                if (LampIsOn(appearance, lamp))
                    lit = true;
            });

            if (lit)
                break;
        }

        Assert.That(lit, Is.True, "Лампа переправы не зажглась, когда поезд приблизился.");

        var passed = false;
        for (var i = 0; i < 80; i++)
        {
            await RunTicksSync(1);
            await server.WaitAssertion(() =>
            {
                if (entMan.Deleted(car) && !LampIsOn(appearance, lamp))
                    passed = true;
            });

            if (passed)
                break;
        }

        Assert.That(passed, Is.True, "Лампа не погасла после того, как поезд проехал переправу.");
    }

    [Test]
    public async Task TrainStopSignalsRailsAndButtonRunsSpawner()
    {
        var server = Server;
        var entMan = server.EntMan;
        var mapSys = server.System<SharedMapSystem>();
        var xformSys = server.System<SharedTransformSystem>();
        var links = server.System<DeviceLinkSystem>();

        EntityUid map = default;
        MapGridComponent grid = null!;
        EntityUid stop = default;
        EntityUid signal = default;
        EntityUid car = default;

        await server.WaitAssertion(() =>
        {
            map = mapSys.CreateMap(out _);
            grid = entMan.EnsureComponent<MapGridComponent>(map);
            foreach (var tile in new[] { new Vector2i(0, 0), new Vector2i(1, 0), new Vector2i(2, 0), new Vector2i(3, 0) })
            {
                mapSys.SetTile(map, grid, tile, new Tile(1));
            }

            SpawnRail(entMan, mapSys, map, grid, new Vector2i(0, 0), RailId);
            stop = entMan.SpawnEntity("TrainStopC17", mapSys.GridTileToLocal(map, grid, new Vector2i(1, 0)));
            signal = entMan.SpawnEntity("TrainRailSignalC17", mapSys.GridTileToLocal(map, grid, new Vector2i(2, 0)));
            SpawnRail(entMan, mapSys, map, grid, new Vector2i(3, 0), RailId);

            links.SaveLinks(null, stop, signal, [("On", "On"), ("Off", "Off")]);
            car = SpawnLocomotive(entMan, mapSys, xformSys, map, grid, new Vector2i(0, 0), Direction.East);
        });

        await RunTicksSync(25);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.Deleted(car), Is.False);
            var xform = entMan.GetComponent<TransformComponent>(car);
            Assert.That(mapSys.WorldToTile(map, grid, xformSys.GetWorldPosition(xform)), Is.EqualTo(new Vector2i(1, 0)));
            Assert.That(entMan.GetComponent<TrainCarComponent>(car).HeldStop, Is.EqualTo(stop));
            Assert.That(entMan.GetComponent<TrainRailSignalComponent>(signal).Blocked, Is.True);

            var depart = new SignalReceivedEvent("Trigger");
            entMan.EventBus.RaiseLocalEvent(stop, ref depart);
        });

        await RunTicksSync(2);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.GetComponent<TrainRailSignalComponent>(signal).Blocked, Is.False);
        });

        await RunTicksSync(40);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.Deleted(car), Is.True);
        });

        EntityUid spawner = default;
        EntityUid line = default;
        await server.WaitAssertion(() =>
        {
            line = mapSys.CreateMap(out _);
            var lineGrid = entMan.EnsureComponent<MapGridComponent>(line);
            for (var y = 0; y <= 8; y++)
            {
                var tile = new Vector2i(0, y);
                mapSys.SetTile(line, lineGrid, tile, new Tile(1));
                SpawnRail(entMan, mapSys, line, lineGrid, tile, RailId);
            }

            spawner = entMan.SpawnEntity("TrainSpawnerC17", mapSys.GridTileToLocal(line, lineGrid, Vector2i.Zero));
            var halt = new SignalReceivedEvent("Off");
            entMan.EventBus.RaiseLocalEvent(spawner, ref halt);
        });

        await RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            Assert.That(CarsOnMap(entMan, line), Is.EqualTo(0));
            var start = new SignalReceivedEvent("On");
            entMan.EventBus.RaiseLocalEvent(spawner, ref start);
        });

        EntityUid launched = default;
        Vector2 held = default;
        for (var i = 0; i < 20; i++)
        {
            await RunTicksSync(1);
            var found = false;
            await server.WaitAssertion(() =>
            {
                if (!TryCarOnMap(entMan, line, out launched))
                    return;

                held = xformSys.GetWorldPosition(entMan.GetComponent<TransformComponent>(launched));
                found = held.Y > 0.2f;
            });

            if (found)
                break;
        }

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.Deleted(launched), Is.False);
            var halt = new SignalReceivedEvent("Toggle");
            entMan.EventBus.RaiseLocalEvent(spawner, ref halt);
        });

        await RunTicksSync(15);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.Deleted(launched), Is.False);
            var pos = xformSys.GetWorldPosition(entMan.GetComponent<TransformComponent>(launched));
            Assert.That(pos, Is.EqualTo(held));

            var again = new SignalReceivedEvent("Toggle");
            entMan.EventBus.RaiseLocalEvent(spawner, ref again);
        });

        await RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.Deleted(launched), Is.False);
            var pos = xformSys.GetWorldPosition(entMan.GetComponent<TransformComponent>(launched));
            Assert.That(pos.Y, Is.GreaterThan(held.Y));
        });
    }

    [Test]
    public async Task CoupledCarTurnsWhenItReachesTheBend()
    {
        var server = Server;
        var entMan = server.EntMan;
        var mapSys = server.System<SharedMapSystem>();
        var xformSys = server.System<SharedTransformSystem>();

        EntityUid map = default;
        MapGridComponent grid = null!;
        EntityUid tail = default;
        EntityUid lead = default;
        var corner = new Vector2i(8, 0);

        await server.WaitAssertion(() =>
        {
            map = mapSys.CreateMap(out _);
            grid = entMan.EnsureComponent<MapGridComponent>(map);
            for (var x = 0; x <= corner.X; x++)
            {
                var tile = new Vector2i(x, 0);
                mapSys.SetTile(map, grid, tile, new Tile(1));
                SpawnRail(entMan, mapSys, map, grid, tile, RailId);
            }

            for (var y = 1; y <= 16; y++)
            {
                var tile = new Vector2i(corner.X, y);
                mapSys.SetTile(map, grid, tile, new Tile(1));
                SpawnRail(entMan, mapSys, map, grid, tile, RailId);
            }

            tail = SpawnLocomotive(entMan, mapSys, xformSys, map, grid, Vector2i.Zero, Direction.East);
            lead = SpawnLocomotive(entMan, mapSys, xformSys, map, grid, new Vector2i(3, 0), Direction.East);
        });

        await RunTicksSync(1);

        Vector2 cornerPos = default;
        var leadTurned = false;

        for (var tick = 0; tick < 90 && !leadTurned; tick++)
        {
            await RunTicksSync(1);
            await server.WaitAssertion(() =>
            {
                Assert.That(entMan.Deleted(tail), Is.False);
                Assert.That(entMan.Deleted(lead), Is.False);

                if (entMan.GetComponent<TrainCarComponent>(lead).Direction != Direction.North)
                    return;

                leadTurned = true;
                cornerPos = mapSys.GridTileToWorld(map, grid, corner).Position;
                var tailCar = entMan.GetComponent<TrainCarComponent>(tail);
                var tailPos = xformSys.GetWorldPosition(tail);
                Assert.That(tailCar.Ahead, Is.EqualTo(lead), "Хвост не сцепился и едет сам");
                Assert.That(tailPos.X, Is.LessThan(cornerPos.X - 0.5f),
                    $"Хвост уже на повороте: {tailPos}, угол {cornerPos}");
                Assert.That(tailCar.Direction, Is.EqualTo(Direction.East),
                    "Хвост повернул вместе с головой, не доехав до угла");
            });
        }

        Assert.That(leadTurned, Is.True, "Голова не повернула на углу");

        var tailTurned = false;
        for (var tick = 0; tick < 120 && !tailTurned; tick++)
        {
            await RunTicksSync(1);
            await server.WaitAssertion(() =>
            {
                Assert.That(entMan.Deleted(tail), Is.False, "Хвост удалился на повороте");
                var tailCar = entMan.GetComponent<TrainCarComponent>(tail);
                var tailPos = xformSys.GetWorldPosition(tail);
                if (tailPos.X < cornerPos.X - 0.45f)
                {
                    Assert.That(tailCar.Direction, Is.EqualTo(Direction.East),
                        $"Хвост повернул в {tailPos}, угол {cornerPos}");
                    return;
                }

                if (tailPos.Y <= cornerPos.Y + 0.35f)
                    return;

                tailTurned = true;
                Assert.That(tailCar.Direction, Is.EqualTo(Direction.North),
                    "Хвост доехал до угла и не повернул");
            });
        }

        Assert.That(tailTurned, Is.True, "Хвост не доехал до угла");
    }

    private async Task<List<(EntityUid Map, Vector2i Tile)>> Drive(EntityUid car, int ticks)
    {
        var server = Server;
        var entMan = server.EntMan;
        var mapSys = server.System<SharedMapSystem>();
        var xformSys = server.System<SharedTransformSystem>();
        var samples = new List<(EntityUid Map, Vector2i Tile)>();

        for (var i = 0; i < ticks; i++)
        {
            await RunTicksSync(1);
            await server.WaitAssertion(() =>
            {
                if (entMan.Deleted(car))
                    return;

                var xform = entMan.GetComponent<TransformComponent>(car);
                if (xform.MapUid is not { } map)
                    return;

                if (!TryGrid(entMan, xform, out var gridUid, out var grid))
                    return;

                var tile = mapSys.WorldToTile(gridUid, grid, xformSys.GetWorldPosition(xform));
                samples.Add((map, tile));
            });
        }

        return samples;
    }

    private static void SpawnRail(
        IEntityManager entMan,
        SharedMapSystem mapSys,
        EntityUid map,
        MapGridComponent grid,
        Vector2i tile,
        string prototype)
    {
        entMan.SpawnEntity(prototype, mapSys.GridTileToLocal(map, grid, tile));
    }

    private static EntityUid SpawnLocomotive(
        IEntityManager entMan,
        SharedMapSystem mapSys,
        SharedTransformSystem xformSys,
        EntityUid map,
        MapGridComponent grid,
        Vector2i tile,
        Direction direction)
    {
        var car = entMan.SpawnEntity(LocomotiveId, mapSys.GridTileToLocal(map, grid, tile));
        var train = entMan.GetComponent<TrainCarComponent>(car);
        train.Direction = direction;
        train.Speed = TestSpeed;
        xformSys.SetWorldRotation(car, direction.ToAngle());
        return car;
    }

    private static bool LampIsOn(SharedAppearanceSystem appearance, EntityUid lamp)
    {
        return appearance.TryGetData(lamp, PoweredLightVisuals.BulbState, out object? state)
               && state is PoweredLightState.On;
    }

    private static int CarsOnMap(IEntityManager entMan, EntityUid map)
    {
        var count = 0;
        var cars = entMan.EntityQueryEnumerator<TrainCarComponent, TransformComponent>();
        while (cars.MoveNext(out _, out _, out var xform))
        {
            if (xform.MapUid == map)
                count++;
        }

        return count;
    }

    private static bool TryCarOnMap(IEntityManager entMan, EntityUid map, out EntityUid car)
    {
        var cars = entMan.EntityQueryEnumerator<TrainCarComponent, TransformComponent>();
        while (cars.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapUid != map)
                continue;

            car = uid;
            return true;
        }

        car = default;
        return false;
    }

    private static bool HasCrossMapJoint(IEntityManager entMan, EntityUid uid)
    {
        if (!entMan.TryGetComponent(uid, out JointComponent? joints))
            return false;

        var map = entMan.GetComponent<TransformComponent>(uid).MapID;
        foreach (var joint in joints.GetJoints.Values)
        {
            var other = joint.BodyAUid == uid ? joint.BodyBUid : joint.BodyAUid;
            if (!entMan.TryGetComponent(other, out TransformComponent? otherXform))
                continue;

            if (otherXform.MapID != map)
                return true;
        }

        return false;
    }

    private static bool SameMapJoint(IEntityManager entMan, EntityUid uid)
    {
        return entMan.TryGetComponent(uid, out JointComponent? joints)
               && joints.GetJoints.Count > 0
               && !HasCrossMapJoint(entMan, uid);
    }

    private static bool HasAnchoredRail(
        IEntityManager entMan,
        SharedMapSystem mapSys,
        EntityUid map,
        MapGridComponent grid,
        Vector2i tile)
    {
        var anchored = mapSys.GetAnchoredEntitiesEnumerator(map, grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (uid is { } entity && entMan.HasComponent<TrainRailComponent>(entity))
                return true;
        }

        return false;
    }

    private static bool TryGrid(
        IEntityManager entMan,
        TransformComponent xform,
        out EntityUid gridUid,
        out MapGridComponent grid)
    {
        if (xform.GridUid is { } gid && entMan.TryGetComponent(gid, out MapGridComponent? onGrid))
        {
            gridUid = gid;
            grid = onGrid;
            return true;
        }

        if (entMan.TryGetComponent(xform.ParentUid, out MapGridComponent? onParent))
        {
            gridUid = xform.ParentUid;
            grid = onParent;
            return true;
        }

        gridUid = EntityUid.Invalid;
        grid = null!;
        return false;
    }
}
