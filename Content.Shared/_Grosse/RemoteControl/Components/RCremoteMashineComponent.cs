using Content.Shared.Whitelist;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Grosse.RemoteControl.Components;

/// <summary>
/// Creates entities and transmits them to <see cref="RCRemoteComputerComponent"/>.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class RCRemoteMashineComponent : Component
{
    /// <summary>
    /// What entity does the machine create.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Entity = new();
}
