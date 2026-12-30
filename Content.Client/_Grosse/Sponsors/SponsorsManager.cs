using System.Linq;
using Content.Corvax.Interfaces.Shared;
using Content.Shared._Grosse.GhostTheme;
using Content.Shared._Grosse.Sponsors;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Client._Grosse.Sponsors;

public sealed partial class SponsorsManager : ISharedSponsorsManager
{
    [Dependency] private IClientNetManager _netMgr = default!;

    public void Initialize()
    {
        _netMgr.RegisterNetMessage<MsgSponsorInfo>(OnUpdate);
    }

    public List<string> GetClientPrototypes()
    {
        return Prototypes.ToList();
    }

    public List<string> GetClientLoadouts()
    {
        return Loadouts.ToList();
    }

    public bool IsClientAllRoles()
    {
        return OpenAllRoles;
    }

    public void Cleanup()
    {
        Reset();
    }

    private void OnUpdate(MsgSponsorInfo message)
    {
        Reset();

#if DEBUG
        foreach (var ghostProto in IoCManager.Resolve<IPrototypeManager>().EnumeratePrototypes<GhostThemePrototype>())
        {
            Prototypes.Add(ghostProto.ID);
        }
#endif

        if (message.Info == null)
            return;

        foreach (var markings in message.Info.AllowedMarkings)
        {
            Prototypes.Add(markings);
        }

        foreach (var loadout in message.Info.Loadouts)
        {
            Loadouts.Add(loadout);
        }

        OpenAllRoles = message.Info.OpenAllRoles;
        Tier = message.Info.Tier ?? 0;
        GhostTheme = message.Info.GhostTheme;
    }

    private void Reset()
    {
        Prototypes.Clear();
        Loadouts.Clear();
        OpenAllRoles = false;
        Tier = 0;
        GhostTheme = null;
    }

    public HashSet<string> Prototypes { get; } = new();
    public HashSet<string> Loadouts { get; } = new();
    public bool OpenAllRoles { get; private set; }
    public int Tier { get; private set; }
    public string? GhostTheme { get; private set; }
}
