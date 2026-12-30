using Content.Shared.Whitelist;
using Robust.Shared.GameStates;

namespace Content.Shared._Grosse.RemoteControl.Components;

/// <summary>
/// It connects to a specific machine using a multitool,
/// which gives it entity, and takes control of that entity.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
public sealed partial class RCRemoteComputerComponent : Component
{
    /// <summary>
    /// Popup to show when the entity bound to this remote is not accessible.
    /// </summary>
    [DataField, AutoNetworkedField]
    public LocId RemoteFailPopup = "rc-remote-fail";

    /// <summary>
    /// Popup that appears when an entity tries to interact with the computer without having access.
    /// </summary>
    [DataField, AutoNetworkedField]
    public LocId RemoteAccessPopup = "rc-remote-access";

    /// <summary>
    /// Popup to show when the remote is used but not bound to entity.
    /// </summary>
    [DataField, AutoNetworkedField]
    public LocId RemoteUnboundPopup = "rc-remote-not-synced";
}
