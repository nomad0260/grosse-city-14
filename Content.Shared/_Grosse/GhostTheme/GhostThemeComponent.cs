using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Grosse.GhostTheme;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class GhostThemeComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField, DataField("ghostTheme")]
    public ProtoId<GhostThemePrototype>? GhostTheme;
}
