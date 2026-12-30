using Content.Corvax.Interfaces.Shared;
using Content.Shared.Preferences.Loadouts;
using Robust.Shared.Prototypes;

namespace Content.Client._Grosse.Sponsors;

public sealed partial class LoadoutsManager : ISharedLoadoutsManager
{
    [Dependency] private ISharedSponsorsManager _sponsorsManager = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    public void Initialize()
    {
    }

    public List<string> GetClientPrototypes()
    {
        var result = new List<string>();
        foreach (var id in _sponsorsManager.GetClientLoadouts())
        {
            if (_prototype.HasIndex<LoadoutPrototype>(id))
                result.Add(id);
        }

        return result;
    }

    public List<LoadoutPrototype> GetClientLoadoutPrototypes()
    {
        var result = new List<LoadoutPrototype>();
        foreach (var clientPrototype in GetClientPrototypes())
        {
            if (_prototype.TryIndex<LoadoutPrototype>(clientPrototype, out var loadout))
                result.Add(loadout);
        }

        return result;
    }
}
