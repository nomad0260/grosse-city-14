using Content.Corvax.Interfaces.Shared;
using Content.Shared.GameTicking;

namespace Content.Server._Grosse.Sponsors;

public sealed partial class SponsorCleanupSystem : EntitySystem
{
    [Dependency] private ISharedSponsorsManager _sponsorsManager = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnCleanup);
    }

    private void OnCleanup(RoundRestartCleanupEvent ev)
    {
        _sponsorsManager.Cleanup();
    }
}
