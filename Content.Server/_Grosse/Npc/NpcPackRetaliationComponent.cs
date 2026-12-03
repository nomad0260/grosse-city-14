using Robust.Shared.Localization;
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

    [DataField]
    public float MeleeReach = 2.5f;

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
