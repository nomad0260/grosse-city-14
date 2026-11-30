using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Grosse.Barnacle;

/// <summary>
/// Hanging barnacle. Grabs one humanoid on its tongue and strangles them until another person kills it.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class BarnacleComponent : Component
{
    [DataField]
    public EntityUid? Victim;

    [DataField]
    public DamageSpecifier StrangleDamage = new()
    {
        DamageDict = new()
        {
            { "Asphyxiation", 8 },
        },
    };

    [DataField]
    public TimeSpan StrangleInterval = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    [AutoPausedField]
    public TimeSpan NextStrangle;

    [DataField]
    public EntProtoId Bones = "MobBarnacleBones";

    /// <summary>
    /// <see cref="Content.Shared.Chat.Prototypes.AutoEmotePrototype"/> played while the victim is held.
    /// </summary>
    [DataField]
    public string GaspEmote = "BarnacledGasp";

    [DataField]
    public SoundSpecifier GrabSound = new SoundPathSpecifier("/Audio/_Grosse/Mobs/Barnacle/latch.ogg");

    [DataField]
    public SoundSpecifier AttackSound = new SoundPathSpecifier("/Audio/_Grosse/Mobs/Barnacle/attack.ogg");

    [DataField]
    public SoundSpecifier DigestSound = new SoundPathSpecifier("/Audio/_Grosse/Mobs/Barnacle/digest.ogg");
}
