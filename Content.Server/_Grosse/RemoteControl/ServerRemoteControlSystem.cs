using Content.Server.Power.Components;
using Content.Shared._Grosse.RemoteControl;
using Content.Shared._Grosse.RemoteControl.Components;
using Content.Shared.Access.Systems;
using Content.Shared.DeviceLinking;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Random.Helpers;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using System.Linq;

namespace Content.Server._Grosse.RemoteControl;

public sealed partial class ServerRemoteControlSystem : RemoteControlSystem
{
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mob = default!;
    [Dependency] private AccessReaderSystem _access = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RCRemoteComputerComponent, ActivateInWorldEvent>(OnActivateInWorld);
    }

    // After upstream, this will be moved to the shared.
    private void OnActivateInWorld(Entity<RCRemoteComputerComponent> ent, ref ActivateInWorldEvent args)
    {
        if (TryComp<ApcPowerReceiverComponent>(ent, out var power) && !power.Powered)
            return;

        if (!_access.IsAllowed(args.User, ent))
        {
            _popup.PopupEntity(Loc.GetString(ent.Comp.RemoteAccessPopup), args.User, args.User, PopupType.Medium);
            return;
        }

        if (!TryComp<RCRemoteComponent>(ent, out var remote))
            return;

        if (remote.BoundTo != null && _mob.IsAlive(remote.BoundTo.Value) && TryComp<RemotelyControllableComponent>(remote.BoundTo, out var controllable))
        {
            TryRemoteControl((remote.BoundTo.Value, controllable), args.User, remote.Config);
            return;
        }

        if (!TryComp<DeviceLinkSourceComponent>(ent, out var deviceLink) || deviceLink.Outputs.Values.Sum(s => s.Count) == 0)
        {
            _popup.PopupClient(Loc.GetString(ent.Comp.RemoteUnboundPopup), args.User, args.User, PopupType.Medium);
            return;
        }

        var random = SharedRandomExtensions.PredictedRandom(_timing, GetNetEntity(ent));
        var mashine = random.Pick(random.Pick(deviceLink.Outputs.Values));

        if (!TryComp<RCRemoteMashineComponent>(mashine, out var remoteMashine) || TryComp<ApcPowerReceiverComponent>(mashine, out var mashinePower) && !mashinePower.Powered)
        {
            _popup.PopupClient(Loc.GetString(ent.Comp.RemoteFailPopup), args.User, args.User, PopupType.Medium);
            return;
        }

        var controllableEntity = Spawn(remoteMashine.Entity, _transform.GetMapCoordinates(mashine));
        var controllableEntityComp = EnsureComp<RemotelyControllableComponent>(controllableEntity);
        TryRemoteControl((controllableEntity, controllableEntityComp), args.User, remote.Config);

        remote.BoundTo = controllableEntity;

        args.Handled = true;
    }
}
