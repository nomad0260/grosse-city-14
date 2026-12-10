#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client._Grosse.Containment;
using Content.IntegrationTests.Fixtures;
using Content.Server._Grosse.Containment;
using Content.Shared._Grosse.Containment;
using Content.Shared.Beam.Components;
using Content.Shared.Interaction;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Grosse;

/// <summary>
/// Пауза не сжигает отсчёты реактора, луч помнит свои сегменты, список эмиттеров
/// видит свежую привязку, сирена глохнет вместе с консолью, отработанный патрон
/// берётся из поля компонента, а клиент двигает ядро через AnimationPlayer.
/// </summary>
[TestFixture]
public sealed class ContainmentReactorTest : GameTest
{
    [Test]
    public async Task PauseKeepsDeadlinesAndStartBlockers()
    {
        var map = await Pair.CreateTestMap();
        try
        {
            EntityUid melting = default;
            EntityUid idle = default;
            EntityUid scram = default;
            TimeSpan pausedAt = default;
            TimeSpan meltingSince = default;
            TimeSpan meltingNext = default;
            TimeSpan meltingOver = default;
            TimeSpan idleNext = default;
            TimeSpan scramAt = default;

            await Server.WaitAssertion(() =>
            {
                var ent = Server.EntMan;
                var timing = SGameTiming;
                var cores = ent.System<ContainmentCoreSystem>();
                var now = timing.CurTime;

                melting = ent.SpawnEntity("DarkCoreReactor", map.GridCoords);
                var melt = ent.GetComponent<ContainmentCoreComponent>(melting);
                melt.IsRunning = false;
                melt.Expansion = 150f;
                melt.ExpansionRecoveryRate = 0f;
                melt.ContainmentIntegrity = 100f;
                melt.ContainmentChangeRate = 0f;
                melt.ExplodeDelay = 45f;
                melt.DestabilizedSince = now - TimeSpan.FromSeconds(43);
                melt.OverpoweredSince = now - TimeSpan.FromSeconds(1);
                // Шаг уже должен наступить после снятия паузы, иначе отсчёт до распада
                // просто не проверяется. Сдвиг самого срока проверяет спокойное ядро.
                melt.NextUpdate = now;
                meltingSince = melt.DestabilizedSince.Value;
                meltingOver = melt.OverpoweredSince.Value;
                meltingNext = melt.NextUpdate;

                idle = ent.SpawnEntity("DarkCoreReactor", map.GridCoords.Offset(new Vector2(6, 0)));
                var idleCore = ent.GetComponent<ContainmentCoreComponent>(idle);
                idleCore.NextUpdate = now + TimeSpan.FromSeconds(10);
                idleNext = idleCore.NextUpdate;
                Assert.That(idleCore.DestabilizedSince, Is.Null);
                Assert.That(idleCore.OverpoweredSince, Is.Null);
                Assert.That(idleCore.ScrammedAt, Is.Null);

                scram = ent.SpawnEntity("DarkCoreReactor", map.GridCoords.Offset(new Vector2(0, 6)));
                var scramCore = ent.GetComponent<ContainmentCoreComponent>(scram);
                scramCore.Temperature = 480f;
                Assert.That(cores.TryGetStartBlocker(scram, scramCore, out var hot), Is.False);
                Assert.That(hot, Is.EqualTo(Loc.GetString("reactor-start-hot",
                    ("temperature", "480"),
                    ("limit", scramCore.ColdStartTemperature.ToString("0")))));

                scramCore.Temperature = scramCore.AmbientTemperature;
                Assert.That(cores.TryGetStartBlocker(scram, scramCore, out var noEmitters), Is.False);
                Assert.That(noEmitters, Is.EqualTo(Loc.GetString("reactor-start-no-emitters")));

                var emitter = ent.SpawnEntity("DarkCoreProjector", map.GridCoords.Offset(new Vector2(2, 12)));
                var stab = ent.GetComponent<ContainmentStabilizerComponent>(emitter);
                stab.Core = scram;
                stab.Enabled = true;
                stab.HasCartridge = true;
                stab.CartridgeResource = 1000f;
                stab.Integrity = 1f;
                stab.Intensity = 180f;
                Assert.That(cores.TryGetStartBlocker(scram, scramCore, out var overdrive), Is.False);
                Assert.That(overdrive, Is.EqualTo(Loc.GetString("reactor-start-overdrive",
                    ("index", 1),
                    ("intensity", "180"),
                    ("limit", "150"))));

                scramCore.ScrammedAt = now - TimeSpan.FromSeconds(5);
                scramCore.RestartLockout = 20f;
                scramAt = scramCore.ScrammedAt.Value;
                Assert.That(cores.TryGetStartBlocker(scram, scramCore, out var lockout), Is.False);
                Assert.That(lockout, Is.EqualTo(Loc.GetString("reactor-start-lockout", ("seconds", "15"))));

                var meta = ent.System<MetaDataSystem>();
                meta.SetEntityPaused(melting, true);
                meta.SetEntityPaused(idle, true);
                meta.SetEntityPaused(scram, true);
                pausedAt = timing.CurTime;
            });

            await Pair.RunTicksSync(await Ticks(4f));

            await Server.WaitAssertion(() =>
            {
                var ent = Server.EntMan;
                Assert.That(ent.Deleted(melting), Is.False, "paused meltdown countdown elapsed in wall time");

                var now = SGameTiming.CurTime;
                var pause = now - pausedAt;
                var meta = ent.System<MetaDataSystem>();
                meta.SetEntityPaused(melting, false);
                meta.SetEntityPaused(idle, false);
                meta.SetEntityPaused(scram, false);

                var melt = ent.GetComponent<ContainmentCoreComponent>(melting);
                Assert.That(melt.DestabilizedSince!.Value - meltingSince, Is.EqualTo(pause));
                Assert.That(melt.OverpoweredSince!.Value - meltingOver, Is.EqualTo(pause));
                Assert.That(melt.NextUpdate - meltingNext, Is.EqualTo(pause));
                Assert.That(melt.ScrammedAt, Is.Null);

                var idleCore = ent.GetComponent<ContainmentCoreComponent>(idle);
                Assert.That(idleCore.DestabilizedSince, Is.Null);
                Assert.That(idleCore.OverpoweredSince, Is.Null);
                Assert.That(idleCore.ScrammedAt, Is.Null);
                Assert.That(idleCore.NextUpdate - idleNext, Is.EqualTo(pause));

                var scramCore = ent.GetComponent<ContainmentCoreComponent>(scram);
                Assert.That(scramCore.ScrammedAt!.Value - scramAt, Is.EqualTo(pause));
                var left = scramCore.RestartLockout - (now - scramCore.ScrammedAt.Value).TotalSeconds;
                Assert.That(left, Is.EqualTo(15).Within(0.05));
                Assert.That(ent.System<ContainmentCoreSystem>().TryGetStartBlocker(scram, scramCore, out var lockout), Is.False);
                Assert.That(lockout, Is.EqualTo(Loc.GetString("reactor-start-lockout",
                    ("seconds", left.ToString("0")))));
            });

            await Pair.RunTicksSync(await Ticks(1f));
            await Server.WaitAssertion(() => Assert.That(Server.EntMan.Deleted(melting), Is.False));

            await Pair.RunTicksSync(await Ticks(3f));
            await Server.WaitAssertion(() => Assert.That(Server.EntMan.Deleted(melting), Is.True));
        }
        finally
        {
            await DeleteMap(map);
        }
    }

    [Test]
    public async Task StabilizerRemembersItsBeamAndPauseSkipsDrain()
    {
        var map = await Pair.CreateTestMap();
        try
        {
            EntityUid core = default;
            EntityUid projector = default;
            EntityUid stranger = default;
            EntityUid cartridge = default;

            await Server.WaitAssertion(() =>
            {
                var ent = Server.EntMan;
                core = ent.SpawnEntity("DarkCoreReactor", map.GridCoords);
                projector = ent.SpawnEntity("DarkCoreProjector", map.GridCoords.Offset(new Vector2(2, 0)));
                stranger = ent.SpawnEntity("DarkCoreStabilizerBeam", map.GridCoords.Offset(new Vector2(8, 8)));
                cartridge = ent.SpawnEntity("DarkCoreCartridgeAlpha", map.GridCoords);
                var user = ent.SpawnEntity("MobHuman", map.GridCoords);

                var stab = ent.GetComponent<ContainmentStabilizerComponent>(projector);
                stab.Core = core;
                var ev = new InteractUsingEvent(user, cartridge, projector, map.GridCoords);
                ent.EventBus.RaiseLocalEvent(projector, ev);

                Assert.That(ev.Handled, Is.True);
                Assert.That(stab.HasCartridge, Is.True);
                Assert.That(stab.Enabled, Is.True);
                Assert.That(stab.CartridgeResource, Is.EqualTo(10000f));
                Assert.That(stab.NextRelink, Is.EqualTo(SGameTiming.CurTime));
                Assert.That(stab.NextRelink, Is.Not.EqualTo(TimeSpan.Zero));

                var second = ent.SpawnEntity("DarkCoreCartridgeAlpha", map.GridCoords);
                var again = new InteractUsingEvent(user, second, projector, map.GridCoords);
                ent.EventBus.RaiseLocalEvent(projector, again);
                Assert.That(again.Handled, Is.True);
                Assert.That(ent.Deleted(second), Is.False);
            });

            await Pair.RunTicksSync(await Ticks(1f));

            float resource = 0;
            await Server.WaitAssertion(() =>
            {
                var ent = Server.EntMan;
                var stab = ent.GetComponent<ContainmentStabilizerComponent>(projector);
                Assert.That(ent.Deleted(cartridge), Is.True);
                Assert.That(stab.Beams, Is.Not.Empty);
                Assert.That(stab.BeamControllers, Is.Not.Empty);
                Assert.That(stab.Beams, Does.Not.Contain(stranger));
                Assert.That(ent.Deleted(stranger), Is.False);

                foreach (var beam in stab.Beams)
                {
                    Assert.That(ent.Deleted(beam), Is.False);
                    Assert.That(ent.HasComponent<BeamComponent>(beam), Is.True);
                }

                foreach (var controller in stab.BeamControllers)
                    Assert.That(ent.Deleted(controller), Is.False);

                Assert.That(stab.CartridgeResource, Is.LessThan(10000f));
                resource = stab.CartridgeResource;
                stab.NextRelink = SGameTiming.CurTime + TimeSpan.FromSeconds(10);
                ent.System<MetaDataSystem>().SetEntityPaused(projector, true);
            });

            await Pair.RunTicksSync(await Ticks(2f));

            await Server.WaitAssertion(() =>
            {
                var ent = Server.EntMan;
                var now = SGameTiming.CurTime;
                ent.System<MetaDataSystem>().SetEntityPaused(projector, false);
                var stab = ent.GetComponent<ContainmentStabilizerComponent>(projector);
                Assert.That(stab.CartridgeResource, Is.EqualTo(resource));
                Assert.That((stab.NextRelink - now).TotalSeconds, Is.EqualTo(10).Within(0.05));
                Assert.That(ent.Deleted(stranger), Is.False);
            });
        }
        finally
        {
            await DeleteMap(map);
        }
    }

    [Test]
    public async Task SpentCartridgeUsesTheComponentPrototype()
    {
        var map = await Pair.CreateTestMap();
        try
        {
            EntityUid projector = default;

            await Server.WaitAssertion(() =>
            {
                var ent = Server.EntMan;
                projector = ent.SpawnEntity("DarkCoreProjector", map.GridCoords);
                var stab = ent.GetComponent<ContainmentStabilizerComponent>(projector);
                stab.HasCartridge = true;
                stab.Enabled = true;
                stab.CartridgeType = DarkCoreCartridgeType.Digamma;
                stab.CartridgeResource = 100f;
                stab.CartridgeMaxResource = 100f;
                stab.CartridgeWearRate = 1000f;
                // Не прототип по умолчанию: спавн должен взять именно поле, а не литерал.
                stab.SpentCartridge = new EntProtoId("DarkCoreCartridgeBeta");
                stab.NextRelink = SGameTiming.CurTime + TimeSpan.FromSeconds(30);
                ent.DirtyFields(projector, stab, null,
                    nameof(ContainmentStabilizerComponent.HasCartridge),
                    nameof(ContainmentStabilizerComponent.Enabled),
                    nameof(ContainmentStabilizerComponent.CartridgeType),
                    nameof(ContainmentStabilizerComponent.CartridgeResource),
                    nameof(ContainmentStabilizerComponent.CartridgeMaxResource));
            });

            await Pair.RunTicksSync(await Ticks(0.5f));

            await Client.WaitAssertion(() =>
            {
                var stab = CEntMan.GetComponent<ContainmentStabilizerComponent>(ToClientUid(projector));
                Assert.That(stab.HasCartridge, Is.True);
                Assert.That(stab.CartridgeType, Is.EqualTo(DarkCoreCartridgeType.Digamma));
                Assert.That(stab.CartridgeResource, Is.EqualTo(100f));
            });

            HashSet<EntityUid> before = new();
            await Server.WaitAssertion(() =>
            {
                var ent = Server.EntMan;
                var query = ent.EntityQueryEnumerator<DarkCoreCartridgeComponent>();
                while (query.MoveNext(out var uid, out _))
                    before.Add(uid);

                var stab = ent.GetComponent<ContainmentStabilizerComponent>(projector);
                stab.CartridgeResource = 0.02f;
                stab.NextRelink = SGameTiming.CurTime;
            });

            await Pair.RunTicksSync(await Ticks(1f));

            await Server.WaitAssertion(() =>
            {
                var ent = Server.EntMan;
                var stab = ent.GetComponent<ContainmentStabilizerComponent>(projector);
                Assert.That(stab.HasCartridge, Is.False);
                Assert.That(stab.Enabled, Is.False);
                Assert.That(stab.CartridgeResource, Is.EqualTo(0f));

                EntityUid spent = default;
                var found = 0;
                var query = ent.EntityQueryEnumerator<DarkCoreCartridgeComponent, MetaDataComponent>();
                while (query.MoveNext(out var uid, out var cartridge, out var meta))
                {
                    if (before.Contains(uid))
                        continue;

                    found++;
                    spent = uid;
                    Assert.That(meta.EntityPrototype?.ID, Is.EqualTo("DarkCoreCartridgeBeta"));
                    Assert.That(cartridge.Kind, Is.EqualTo(DarkCoreCartridgeType.Digamma));
                }

                Assert.That(found, Is.EqualTo(1), "spent cartridge was not spawned from the component field");
                Assert.That(ent.Deleted(spent), Is.False);
            });

            await Client.WaitAssertion(() =>
            {
                var stab = CEntMan.GetComponent<ContainmentStabilizerComponent>(ToClientUid(projector));
                Assert.That(stab.HasCartridge, Is.False);
                Assert.That(stab.Enabled, Is.False);
                Assert.That(stab.CartridgeResource, Is.EqualTo(0f));
            });
        }
        finally
        {
            await DeleteMap(map);
        }
    }

    [Test]
    public async Task StabilizerListFollowsCurrentLinks()
    {
        var map = await Pair.CreateTestMap();
        try
        {
            await Server.WaitAssertion(() =>
            {
                var ent = Server.EntMan;
                var cores = ent.System<ContainmentCoreSystem>();
                var core = ent.SpawnEntity("DarkCoreReactor", map.GridCoords);
                var east = SpawnLinked(ent, map, core, new Vector2(2, 0));
                var north = SpawnLinked(ent, map, core, new Vector2(0, 2));
                var west = SpawnLinked(ent, map, core, new Vector2(-2, 0));

                Assert.That(cores.GetSortedStabilizers(core).Select(emitter => emitter.Owner),
                    Is.EquivalentTo(new[] { east, north, west }));

                var south = SpawnLinked(ent, map, core, new Vector2(0, -2));
                Assert.That(cores.GetSortedStabilizers(core).Select(emitter => emitter.Owner),
                    Is.EquivalentTo(new[] { south, east, north, west }));

                ent.DeleteEntity(core);
                Assert.That(cores.GetSortedStabilizers(core), Is.Empty);
            });
        }
        finally
        {
            await DeleteMap(map);
        }
    }

    [Test]
    public async Task PausingTheConsoleStopsTheSiren()
    {
        var map = await Pair.CreateTestMap();
        try
        {
            EntityUid console = default;

            await Server.WaitAssertion(() =>
            {
                var ent = Server.EntMan;
                var core = ent.SpawnEntity("DarkCoreReactor", map.GridCoords);
                var comp = ent.GetComponent<ContainmentCoreComponent>(core);
                var now = SGameTiming.CurTime;
                comp.IsRunning = true;
                comp.StartupTimer = comp.StartupDelay;
                comp.Expansion = 150f;
                comp.ExpansionRate = 0f;
                comp.ExpansionRecoveryRate = 0f;
                comp.ContainmentIntegrity = 100f;
                comp.ContainmentChangeRate = 0f;
                comp.StabilityChangeRate = 0f;
                comp.ExplodeDelay = 300f;
                comp.DestabilizedSince = now;
                comp.State = ContainmentCoreState.Expanding;
                comp.NextUpdate = now;

                console = ent.SpawnEntity("DarkCoreConsole", map.GridCoords.Offset(new Vector2(3, 0)));
                var terminal = ent.GetComponent<ContainmentConsoleComponent>(console);
                terminal.Core = core;
                terminal.Mode = ReactorConsoleMode.Full;
                terminal.NextAlarmCheck = now;
            });

            await Pair.RunTicksSync(await Ticks(3f));

            EntityUid siren = default;
            await Server.WaitAssertion(() =>
            {
                Assert.That(TryFindByName(Server.EntMan, "core_far_uncontained_loop1", out siren), Is.True,
                    "expanding core did not start the siren");
                Server.EntMan.System<MetaDataSystem>().SetEntityPaused(console, true);
            });

            await Pair.RunTicksSync(await Ticks(0.5f));

            await Server.WaitAssertion(() =>
            {
                Assert.That(Server.EntMan.Deleted(siren), Is.True);
                Assert.That(TryFindByName(Server.EntMan, "45seconds", out _), Is.False);
            });
        }
        finally
        {
            await DeleteMap(map);
        }
    }

    [Test]
    public async Task ReactorLinesResolve()
    {
        await Server.WaitAssertion(() =>
        {
            AssertResolved("reactor-alarm-expanding", ("expansion", "12"), ("stability", "34"), ("seconds", "45"));
            AssertResolved("reactor-alarm-expanding-stopped", ("expansion", "12"), ("stability", "34"), ("seconds", "45"));
            AssertResolved("reactor-alarm-containment-failure", ("integrity", "8"), ("seconds", "30"));
            AssertResolved("reactor-alarm-containment-failure-stopped", ("integrity", "8"), ("seconds", "30"));
            AssertResolved("reactor-alarm-compressing", ("compression", "300"), ("density", "110"), ("seconds", "20"));
            AssertResolved("reactor-alarm-start-aborted");
            AssertResolved("reactor-alarm-emergency-stop");
            AssertResolved("reactor-alarm-clear");
            AssertResolved("reactor-alarm-temperature-critical", ("temperature", "910"));
            AssertResolved("reactor-alarm-temperature-high", ("temperature", "720"));
            AssertResolved("reactor-ui-on");
            AssertResolved("reactor-ui-off");
            AssertResolved("reactor-assembly-none");

            Assert.That(DarkCoreCartridgeData.GetName(DarkCoreCartridgeType.Alpha), Does.Not.Contain("reactor-cartridge"));
            Assert.That(DarkCoreCartridgeData.GetName(DarkCoreCartridgeType.Beta), Does.Not.Contain("reactor-cartridge"));
            Assert.That(DarkCoreCartridgeData.GetName(DarkCoreCartridgeType.Gamma), Does.Not.Contain("reactor-cartridge"));
            Assert.That(DarkCoreCartridgeData.GetName(DarkCoreCartridgeType.Digamma), Does.Not.Contain("reactor-cartridge"));
            Assert.That(DarkCoreCartridgeData.GetName((DarkCoreCartridgeType)255), Is.EqualTo(Loc.GetString("reactor-cartridge-none")));
        });
    }

    [Test]
    public async Task CoreVisualFollowsTheRunningCore()
    {
        var map = await Pair.CreateTestMap();
        try
        {
            EntityUid core = default;
            await Server.WaitAssertion(() =>
            {
                var ent = Server.EntMan;
                core = ent.SpawnEntity("DarkCoreReactor", map.GridCoords);
                var comp = ent.GetComponent<ContainmentCoreComponent>(core);
                comp.IsRunning = true;
                comp.State = ContainmentCoreState.Nominal;
                comp.Expansion = 40f;
                comp.Stability = 80f;
                comp.Temperature = 320f;
                comp.NextUpdate = SGameTiming.CurTime + TimeSpan.FromHours(1);
                ent.Dirty(core, comp);
            });

            await Pair.RunTicksSync(await Ticks(1.5f));

            float phase = 0;
            await Client.WaitAssertion(() =>
            {
                var uid = ToClientUid(core);
                var visuals = CEntMan.GetComponent<ContainmentCoreVisualsComponent>(uid);
                Assert.That(visuals.Shown, Is.True);
                Assert.That(visuals.NextVisual, Is.GreaterThan(TimeSpan.Zero));
                Assert.That(HasCoreAnimation(uid), Is.True);
                phase = visuals.Phase;
            });

            await Pair.RunTicksSync(await Ticks(0.5f));

            await Client.WaitAssertion(() =>
            {
                var uid = ToClientUid(core);
                Assert.That(CEntMan.GetComponent<ContainmentCoreVisualsComponent>(uid).Phase, Is.GreaterThan(phase));
            });

            await Server.WaitAssertion(() => Server.EntMan.System<MetaDataSystem>().SetEntityPaused(core, true));
            await Pair.RunTicksSync(10);

            float pausedPhase = 0;
            await Client.WaitAssertion(() =>
            {
                var uid = ToClientUid(core);
                Assert.That(CEntMan.GetComponent<MetaDataComponent>(uid).EntityPaused, Is.True);
                pausedPhase = CEntMan.GetComponent<ContainmentCoreVisualsComponent>(uid).Phase;
            });

            await Pair.RunTicksSync(await Ticks(1f));

            await Client.WaitAssertion(() =>
            {
                var uid = ToClientUid(core);
                var later = CEntMan.GetComponent<ContainmentCoreVisualsComponent>(uid).Phase;
                Assert.That(later - pausedPhase, Is.LessThan(0.1f));
            });

            await Server.WaitAssertion(() =>
            {
                var ent = Server.EntMan;
                ent.System<MetaDataSystem>().SetEntityPaused(core, false);
                var comp = ent.GetComponent<ContainmentCoreComponent>(core);
                comp.IsRunning = false;
                comp.Expansion = 0f;
                comp.State = ContainmentCoreState.Offline;
                comp.NextUpdate = SGameTiming.CurTime + TimeSpan.FromHours(1);
                ent.Dirty(core, comp);
            });

            await Pair.RunTicksSync(await Ticks(1.5f));

            await Client.WaitAssertion(() =>
            {
                var uid = ToClientUid(core);
                var visuals = CEntMan.GetComponent<ContainmentCoreVisualsComponent>(uid);
                Assert.That(visuals.Shown, Is.False);
                Assert.That(HasCoreAnimation(uid), Is.False);
            });
        }
        finally
        {
            await DeleteMap(map);
        }
    }

    private async Task<int> Ticks(float seconds)
    {
        var tickSeconds = 1f / 30f;
        await Server.WaitAssertion(() => tickSeconds = (float)SGameTiming.TickPeriod.TotalSeconds);
        return Math.Max(1, (int)Math.Ceiling(seconds / tickSeconds));
    }

    private async Task DeleteMap(TestMapData map)
    {
        await Server.WaitAssertion(() => Server.EntMan.System<SharedMapSystem>().DeleteMap(map.MapId));
    }

    private static EntityUid SpawnLinked(EntityManager ent, TestMapData map, EntityUid core, Vector2 offset)
    {
        var uid = ent.SpawnEntity("DarkCoreProjector", map.GridCoords.Offset(offset));
        ent.GetComponent<ContainmentStabilizerComponent>(uid).Core = core;
        return uid;
    }

    private bool HasCoreAnimation(EntityUid uid)
    {
        return CEntMan.System<AnimationPlayerSystem>()
            .HasRunningAnimation(uid, ContainmentCoreVisualsComponent.AnimationKey);
    }

    private static bool TryFindByName(EntityManager ent, string fragment, out EntityUid found)
    {
        var query = ent.EntityQueryEnumerator<MetaDataComponent>();
        while (query.MoveNext(out var uid, out var meta))
        {
            if (!meta.EntityName.Contains(fragment, StringComparison.Ordinal))
                continue;

            found = uid;
            return true;
        }

        found = default;
        return false;
    }

    private static void AssertResolved(string key, params (string, object)[] args)
    {
        var text = Loc.GetString(key, args);
        Assert.That(text, Does.Not.Contain(key));
        foreach (var (_, value) in args)
            Assert.That(text, Does.Contain(value.ToString()));
    }
}
