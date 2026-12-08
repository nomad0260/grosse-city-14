using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Content.Shared._Grosse.Lobby;
using NUnit.Framework;
using Robust.Shared.IoC;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Utility;

namespace Content.Tests.Shared._Grosse;

/// <summary>
/// Release packs every <c>.rsi/</c> file into the RSI itself, so a lobby path must
/// name the <c>.rsi</c> and a state, never a png inside that folder.
/// </summary>
[TestFixture]
[TestOf(typeof(AnimatedLobbyScreenPrototype))]
public sealed class AnimatedLobbyScreenPrototypeTest : ContentUnitTest
{
    private const string PrototypeRelativePath = "Resources/Prototypes/_Grosse/lobbyscreens.yml";

    private IPrototypeManager _prototypes = default!;
    private string _repoRoot = default!;

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        IoCManager.Resolve<ISerializationManager>().Initialize();
        _prototypes = IoCManager.Resolve<IPrototypeManager>();
        _prototypes.Initialize();

        _repoRoot = FindRepoRoot();
        _prototypes.LoadString(File.ReadAllText(Path.Combine(_repoRoot, PrototypeRelativePath)));
        _prototypes.ResolveResults();
    }

    [Test]
    public void PathsStayOutsideCompiledRsiFiles()
    {
        var screens = _prototypes.EnumeratePrototypes<AnimatedLobbyScreenPrototype>().ToList();

        Assert.That(screens.Select(proto => proto.ID), Is.SupersetOf(new[]
        {
            "GrosseLobby",
            "Hl2FoxyanZero",
            "Hl2MEPH",
            "Hl2BarnacleDoner"
        }));

        Assert.Multiple(() =>
        {
            foreach (var proto in screens)
            {
                var path = proto.Path.ToString();
                Assert.That(path, Does.Not.Contain(".rsi/"),
                    $"{proto.ID} points at a file inside an RSI. Release compiles that folder away; use the .rsi path and a state.");

                if (string.IsNullOrEmpty(proto.State))
                {
                    Assert.That(proto.Specifier, Is.InstanceOf<SpriteSpecifier.Texture>());
                    var texture = (SpriteSpecifier.Texture)proto.Specifier;
                    Assert.That(texture.TexturePath.ToString(), Is.EqualTo(path));
                    Assert.That(proto.Path.Extension, Is.AnyOf("png", "jpg", "jpeg", "webp"));
                    Assert.That(File.Exists(ToDiskPath(proto.Path)), Is.True, $"{proto.ID} texture is missing");
                    continue;
                }

                Assert.That(proto.Path.Extension, Is.EqualTo("rsi"), $"{proto.ID} animation must point at the .rsi, not a file inside it");
                Assert.That(proto.Specifier, Is.InstanceOf<SpriteSpecifier.Rsi>());
                var rsi = (SpriteSpecifier.Rsi)proto.Specifier;
                Assert.That(rsi.RsiPath.ToString(), Is.EqualTo(path));
                Assert.That(rsi.RsiState, Is.EqualTo(proto.State));
                Assert.That(RsiStateNames(proto.Path), Does.Contain(proto.State),
                    $"{proto.ID} state {proto.State} is not in the RSI metadata");
            }
        });
    }

    [Test]
    public void InnerRsiFileIsNotAValidLobbyPath()
    {
        var compiledAway = new ResPath("/Textures/_Grosse/lobby.rsi/lobby.png");
        var rsi = new ResPath("/Textures/_Grosse/lobby.rsi");

        Assert.That(compiledAway.ToString(), Does.Contain(".rsi/"));
        Assert.That(rsi.ToString(), Does.Not.Contain(".rsi/"));
        Assert.That(rsi.Extension, Is.EqualTo("rsi"));
    }

    private string ToDiskPath(ResPath path)
    {
        var relative = path.ToString().TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        return Path.Combine(_repoRoot, "Resources", relative);
    }

    private string[] RsiStateNames(ResPath rsiPath)
    {
        var metaPath = Path.Combine(ToDiskPath(rsiPath), "meta.json");
        Assert.That(File.Exists(metaPath), Is.True, $"{rsiPath} has no meta.json");

        using var document = JsonDocument.Parse(File.ReadAllText(metaPath));
        return document.RootElement.GetProperty("states")
            .EnumerateArray()
            .Select(state => state.GetProperty("name").GetString())
            .Where(name => name != null)
            .Cast<string>()
            .ToArray();
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, PrototypeRelativePath)))
                return dir.FullName;

            dir = dir.Parent;
        }

        Assert.Fail($"Could not find {PrototypeRelativePath} above {AppContext.BaseDirectory}");
        return "";
    }
}
