using Content.IntegrationTests.Fixtures;
using Content.Server.GameTicking;
using Content.Shared.CCVar;
using Robust.Shared.Configuration;

namespace Content.IntegrationTests.Tests._Grosse;

/// <summary>
/// Temporary: load the Dev station and run the same path as the golobby command.
/// </summary>
[TestFixture]
[Category("CiHeavy")]
public sealed class GoLobbyDevMapTest : GameTest
{
    public override PoolSettings PoolSettings => new()
    {
        Dirty = true,
        DummyTicker = false,
        Connected = false,
        Map = "Dev",
    };

    [Test]
    [Timeout(900000)]
    public async Task GoLobbyOnLoadedDevMap()
    {
        var server = Pair.Server;
        var ticker = server.System<GameTicker>();
        var cfg = server.ResolveDependency<IConfigurationManager>();

        await server.WaitIdleAsync();
        await Pair.RunTicksSync(60);

        await server.WaitAssertion(() =>
        {
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
            cfg.SetCVar(CCVars.GameLobbyEnabled, true);
            ticker.RestartRound();
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.PreRoundLobby));
        });

        await Pair.RunTicksSync(20);
    }
}
