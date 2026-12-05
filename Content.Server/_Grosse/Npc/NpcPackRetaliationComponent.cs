using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Grosse.Npc;

/// <summary>
/// Hitting any member makes the attacker a personal enemy of the whole group on this map.
/// Guards do not chase: combat is limited to melee range in their HTN.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class NpcPackRetaliationComponent : Component
{
    [DataField]
    public string Group = "RationVendor";

    /// <summary>
    /// Spoken when a remembered enemy is outside <see cref="MeleeReach"/>, so the group stays put.
    /// Empty on members who should not talk, such as the vendor.
    /// </summary>
    [DataField]
    public List<LocId> HoldLines = new();

    /// <summary>
    /// Spoken by this member when a chase is dropped for being too far from the post.
    /// The vendor carries these. Guards leave the list empty.
    /// </summary>
    [DataField]
    public List<LocId> RecallLines = new();

    [DataField]
    public float MeleeReach = 2.5f;

    /// <summary>
    /// Drops the whole chase when this member wanders farther than this from its post.
    /// The post is the protectee, unless <see cref="AnchorToSpawn"/> is set.
    /// Zero disables that check.
    /// </summary>
    [DataField]
    public float LeashRange = 8f;

    /// <summary>
    /// Keep this member inside <see cref="LeashRange"/> of the coordinates where it spawned.
    /// </summary>
    [DataField]
    public bool AnchorToSpawn;

    /// <summary>
    /// Filled on map init when <see cref="AnchorToSpawn"/> is set.
    /// </summary>
    [DataField]
    public EntityCoordinates SpawnAnchor;

    /// <summary>
    /// A remembered attacker farther than this from the protectee is forgotten.
    /// Null uses <see cref="LeashRange"/>. Zero keeps the attacker no matter how far they ran.
    /// </summary>
    [DataField]
    public float? HostileLeashRange;

    /// <summary>
    /// Forget an attacker this member cannot see from where it is standing.
    /// </summary>
    [DataField]
    public bool RequireLineOfSight;

    /// <summary>
    /// How far <see cref="RequireLineOfSight"/> can see.
    /// </summary>
    [DataField]
    public float SightRange = 10f;

    [DataField]
    public TimeSpan LineCooldown = TimeSpan.FromSeconds(8);

    /// <summary>
    /// How often this member checks whether to say a hold line.
    /// Each member keeps its own timer so a crowd does not all check on the same tick.
    /// </summary>
    [DataField]
    public float SpeakCheckInterval = 1f;

    /// <summary>
    /// When this member next checks whether to say a hold line.
    /// Null until the current fight schedules one. Shifted forward while the entity is paused.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    [AutoPausedField]
    public TimeSpan? NextSpeakCheck;
}
