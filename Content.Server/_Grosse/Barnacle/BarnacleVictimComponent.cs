namespace Content.Server._Grosse.Barnacle;

/// <summary>
/// Marks a mob currently held by a barnacle, and remembers which restraints this grab added.
/// </summary>
[RegisterComponent]
public sealed partial class BarnacleVictimComponent : Component
{
    [DataField]
    public EntityUid Barnacle;

    /// <summary>
    /// Emote prototype id that is still allowed, so the victim can only choke.
    /// </summary>
    [DataField]
    public string AllowedEmote = "Gasp";

    public bool AddedBlockMovement;
    public bool HadBlockMovement;
    public bool OldBlockInteraction;
    public bool OldBlockUse;

    public bool AddedMuted;
    public bool AddedPacified;
    public bool AddedAutoEmote;
    public bool AddedGasp;
    public bool Restored;

    public List<EntityUid> DisabledActions = new();
}
