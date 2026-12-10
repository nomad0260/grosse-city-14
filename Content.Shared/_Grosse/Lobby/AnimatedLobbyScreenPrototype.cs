using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._Grosse.Lobby;

/// <summary>
/// Lobby screen shown full-screen. A <see cref="State"/> plays an RSI animation;
/// without one the path is a still image.
/// </summary>
[Prototype]
public sealed partial class AnimatedLobbyScreenPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public ResPath Path = default!;

    /// <summary>
    /// RSI state to animate. Empty for a static texture.
    /// </summary>
    [DataField]
    public string? State;

    public SpriteSpecifier Specifier
    {
        get
        {
            if (string.IsNullOrEmpty(State))
                return new SpriteSpecifier.Texture(Path);

            return new SpriteSpecifier.Rsi(Path, State);
        }
    }
}
