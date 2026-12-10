using Robust.Shared.GameStates;

namespace Content.Shared._Grosse.Containment;

/// <summary>
/// Вспомогательная система реактора: сдерживающий контур, радиационный экран или охлаждающий блок.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ReactorSupportComponent : Component
{
    [DataField, AutoNetworkedField]
    public ReactorSupportKind Kind = ReactorSupportKind.ContainmentLoop;

    /// <summary>Эффективность контура или экрана.</summary>
    [DataField, AutoNetworkedField]
    public float Efficiency = 1f;

    [DataField, AutoNetworkedField]
    public float Integrity = 1f;

    /// <summary>Прибавка к запасу сдерживания ядра, пока контур исправен.</summary>
    [DataField]
    public float ContainmentBonus = 10f;

    /// <summary>Прибавка к стабилизации ядра, пока контур исправен.</summary>
    [DataField]
    public float StabilizationBonus;

    /// <summary>Мощность отвода тепла для охладителей, единиц тепла в секунду.</summary>
    [DataField]
    public float CoolingCapacity = 50f;

    /// <summary>
    /// Во сколько раз охладитель тратит больше хладагента: форсаж обслуживаемого
    /// эмиттера сверх 100% требует большей прокачки. Считает ядро при распределении.
    /// </summary>
    [ViewVariables]
    public float CoolantDemand = 1f;

    /// <summary>Радиус работы контура/экрана или обслуживания эмиттера охладителем.</summary>
    [DataField]
    public float Range = 12f;

    /// <summary>
    /// Доминирующий хладагент в баке охладителя. Нужен ядру, чтобы применить
    /// профиль жидкости к патрону обслуживаемого эмиттера.
    /// </summary>
    [ViewVariables]
    public string? CoolantReagent;

    /// <summary>Цвета исправности в осмотре.</summary>
    [DataField]
    public IntegrityExamineColors IntegrityColors = new();
}

/// <summary>
/// Пороги и цвета исправности для текста осмотра. Значение — доля от 0 до 1.
/// </summary>
[DataDefinition]
public sealed partial class IntegrityExamineColors
{
    /// <summary>С этого значения и выше текст зелёный.</summary>
    [DataField]
    public float GoodAt = 0.6f;

    /// <summary>С этого значения и до <see cref="GoodAt"/> текст жёлтый. Ниже — красный.</summary>
    [DataField]
    public float WarnAt = 0.25f;

    [DataField]
    public Color Good = Color.FromHex("#7BE07B");

    [DataField]
    public Color Warn = Color.FromHex("#FFB347");

    [DataField]
    public Color Bad = Color.FromHex("#FF6B6B");

    public string ColorFor(float integrity)
    {
        var color = integrity >= GoodAt ? Good : integrity >= WarnAt ? Warn : Bad;
        return color.ToHexNoAlpha();
    }
}
