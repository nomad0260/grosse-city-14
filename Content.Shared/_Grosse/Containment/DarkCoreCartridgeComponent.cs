using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Grosse.Containment;

/// <summary>
/// Тип патрона эмиттера. Один корпус эмиттера может использовать любой из них.
/// </summary>
public enum DarkCoreCartridgeType : byte
{
    Alpha,
    Beta,
    Gamma,
    Digamma,
}

/// <summary>
/// Сменный патрон эмиттера: коэффициенты луча и расход ресурса.
/// </summary>
[RegisterComponent]
public sealed partial class DarkCoreCartridgeComponent : Component
{
    [DataField]
    public DarkCoreCartridgeType Kind = DarkCoreCartridgeType.Alpha;

    [DataField]
    public float Resource = 10000f;

    [DataField]
    public float MaxResource = 10000f;

    [DataField]
    public float Stabilization = 1f;

    [DataField]
    public float Compression = 0.5f;

    [DataField]
    public float Energy = 1f;

    [DataField]
    public float Heat = 0.5f;

    [DataField]
    public float WearRate = 10f;
}

public static class DarkCoreCartridgeData
{
    public static string GetName(DarkCoreCartridgeType type)
    {
        return Loc.GetString(type switch
        {
            DarkCoreCartridgeType.Alpha => "reactor-cartridge-alpha",
            DarkCoreCartridgeType.Beta => "reactor-cartridge-beta",
            DarkCoreCartridgeType.Gamma => "reactor-cartridge-gamma",
            DarkCoreCartridgeType.Digamma => "reactor-cartridge-digamma",
            _ => "reactor-cartridge-none",
        });
    }

    public static readonly EntProtoId Alpha = "DarkCoreCartridgeAlpha";
    public static readonly EntProtoId Beta = "DarkCoreCartridgeBeta";
    public static readonly EntProtoId Gamma = "DarkCoreCartridgeGamma";
    public static readonly EntProtoId Digamma = "DarkCoreCartridgeDigamma";

    public static EntProtoId GetEntityId(DarkCoreCartridgeType type)
    {
        return type switch
        {
            DarkCoreCartridgeType.Alpha => Alpha,
            DarkCoreCartridgeType.Beta => Beta,
            DarkCoreCartridgeType.Gamma => Gamma,
            DarkCoreCartridgeType.Digamma => Digamma,
            _ => Alpha,
        };
    }
}
