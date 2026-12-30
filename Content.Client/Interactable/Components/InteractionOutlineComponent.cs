namespace Content.Client.Interactable.Components;

/// <summary>
///     Gives moused-over entities an interaction outline.
/// </summary>
[RegisterComponent]
public sealed partial class InteractionOutlineComponent : Component
{
    public bool InRange;
    public int LastRenderScale;
    public bool Active;
}
