using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Client._Grosse.Containment;

/// <summary>
/// Клиентский профиль анимации ядра. Движение считает <see cref="ContainmentCoreVisualTrack"/>,
/// а система обновляет эти числа только когда профиль изменился.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class ContainmentCoreVisualsComponent : Component
{
    public const string AnimationKey = "darkcore-core";

    /// <summary>Следующая сверка профиля с состоянием ядра. На паузе сдвигается.</summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    [AutoPausedField]
    public TimeSpan NextVisual;

    public int ProfileKey = -1;

    public bool Shown;
    public bool CoreRunning;
    public bool SparkVisible;
    public bool Danger;

    /// <summary>Время движения. Его копит трек, поэтому пауза карты его не перескакивает.</summary>
    public float Phase;

    public float CoreScale = 1f;
    public float RingBase = 1f;
    public float RingPulse = 0.02f;
    public float RingSpeed = 2f;
    public float SpinSpeed = 12f;
    public float BeatSpeed = 2f;
    public float Expansion;
    public float Heat;
    public float Stress;
    public float LightEnergy = 8f;

    public Color RingColor = Color.White;
    public Color GlowColor = Color.White;
}
