using System.Diagnostics.CodeAnalysis;
using Content.Corvax.Interfaces.Shared;
using Robust.Shared.Network;

namespace Content.Server._Grosse.Sponsors;

public sealed partial class LoadoutsManager : ISharedLoadoutsManager
{
    [Dependency] private ISharedSponsorsManager _sponsorsManager = default!;

    public void Initialize()
    {
    }

    public bool TryGetServerPrototypes(NetUserId userId, [NotNullWhen(true)] out List<string>? prototypes)
    {
        return _sponsorsManager.TryGetLoadouts(userId, out prototypes);
    }
}
