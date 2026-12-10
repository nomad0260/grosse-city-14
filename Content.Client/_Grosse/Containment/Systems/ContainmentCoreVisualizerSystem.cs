using System.Numerics;
using Content.Shared._Grosse.Containment;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Client._Grosse.Containment;

/// <summary>
/// Живой визуал ядра РТМ. Постамент виден всегда, остальные слои — пока ядро
/// работает или ещё не остыло. Кадры pulse и sparks крутит сам спрайт.
/// Вращение колец, ореол, ударную волну и орбиту искр ведёт AnimationPlayer:
/// он пропускает сущность на паузе. Профиль (цвета, масштаб, скорость)
/// пересчитывается не каждый кадр, а раз в интервал ядра.
/// </summary>
public sealed partial class ContainmentCoreVisualizerSystem : EntitySystem
{
    private const int HaloLayer = 1;
    private const int CoronaLayer = 2;
    private const int CoreLayer = 3;
    private const int AccretionLayer = 4;
    private const int OuterAccretionLayer = 5;
    private const int ShockwaveLayer = 6;
    private const int SparkALayer = 7;
    private const int SparkBLayer = 8;

    private static readonly TimeSpan ClipLength = TimeSpan.FromSeconds(4);

    private static readonly Color HotColor = Color.FromHex("#FFB25E");
    private static readonly Color InitializationRingColor = Color.FromHex("#AFC8FF");
    private static readonly Color NominalRingColor = Color.FromHex("#E4D4FF");
    private static readonly Color OverloadRingColor = Color.FromHex("#FFD59A");
    private static readonly Color ExpandingRingColor = Color.FromHex("#FFAB8C");
    private static readonly Color CompressingRingColor = Color.FromHex("#FF9BC0");
    private static readonly Color FailureRingColor = Color.FromHex("#FFF0F0");

    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private PointLightSystem _light = default!;
    [Dependency] private AnimationPlayerSystem _animation = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ContainmentCoreVisualsComponent, ComponentInit>(OnVisualsInit);
        SubscribeLocalEvent<ContainmentCoreVisualsComponent, AnimationCompletedEvent>(OnAnimationCompleted);
    }

    public override void Update(float frameTime)
    {
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ContainmentCoreComponent, SpriteComponent, MetaDataComponent>();

        while (query.MoveNext(out var uid, out var core, out var sprite, out var meta))
        {
            if (Paused(uid, meta) || !_sprite.LayerExists((uid, sprite), CoreLayer))
                continue;

            var visuals = EnsureComp<ContainmentCoreVisualsComponent>(uid);

            if (now < visuals.NextVisual)
                continue;

            visuals.NextVisual = now + core.UpdateInterval;
            RefreshProfile(uid, core, sprite, visuals);
        }
    }

    private void OnVisualsInit(Entity<ContainmentCoreVisualsComponent> ent, ref ComponentInit args)
    {
        var window = TimeSpan.FromSeconds(0.25f);
        if (TryComp<ContainmentCoreComponent>(ent, out var core))
            window = core.UpdateInterval;

        ent.Comp.NextVisual = _timing.CurTime + _random.Next(window);
    }

    private void OnAnimationCompleted(EntityUid uid, ContainmentCoreVisualsComponent visuals, AnimationCompletedEvent args)
    {
        if (args.Key != ContainmentCoreVisualsComponent.AnimationKey || !args.Finished || !visuals.Shown)
            return;

        PlayClip(uid);
    }

    /// <summary>Кадр трека: только движение, параметры уже лежат на компоненте.</summary>
    public void Advance(EntityUid uid, float frameTime)
    {
        if (!TryComp<ContainmentCoreVisualsComponent>(uid, out var visuals) ||
            !visuals.Shown ||
            !TryComp<SpriteComponent>(uid, out var sprite))
        {
            return;
        }

        visuals.Phase += frameTime;
        var time = visuals.Phase;

        var ringScale = visuals.RingBase *
                        (1f + 0.10f * visuals.Expansion) *
                        (1f + visuals.RingPulse * MathF.Sin(time * visuals.RingSpeed));

        if (_sprite.LayerExists((uid, sprite), AccretionLayer))
        {
            _sprite.LayerSetRotation((uid, sprite), AccretionLayer, Angle.FromDegrees(time * visuals.SpinSpeed % 360f));
            _sprite.LayerSetScale((uid, sprite), AccretionLayer, new Vector2(ringScale, ringScale));
        }

        if (_sprite.LayerExists((uid, sprite), OuterAccretionLayer))
        {
            var outerScale = ringScale * 1.13f;
            _sprite.LayerSetRotation((uid, sprite), OuterAccretionLayer,
                Angle.FromDegrees(-(time * visuals.SpinSpeed * 0.55f) % 360f));
            _sprite.LayerSetScale((uid, sprite), OuterAccretionLayer, new Vector2(outerScale, outerScale));
        }

        var haloAlpha = Math.Clamp(
            0.30f + 0.10f * MathF.Sin(time * visuals.BeatSpeed * 0.5f) + visuals.Heat * 0.15f + (visuals.Danger ? 0.18f : 0f),
            0f,
            0.8f);

        if (_sprite.LayerExists((uid, sprite), HaloLayer))
        {
            _sprite.LayerSetColor((uid, sprite), HaloLayer, visuals.GlowColor.WithAlpha(haloAlpha));
            var haloScale = ringScale * (0.92f + 0.08f * visuals.Expansion);
            _sprite.LayerSetScale((uid, sprite), HaloLayer, new Vector2(haloScale, haloScale));
        }

        if (_sprite.LayerExists((uid, sprite), CoronaLayer))
        {
            var coronaAlpha = Math.Clamp(0.12f + 0.24f * visuals.Stress + visuals.Heat * 0.08f, 0f, 0.55f);
            _sprite.LayerSetColor((uid, sprite), CoronaLayer, visuals.GlowColor.WithAlpha(coronaAlpha));
            _sprite.LayerSetRotation((uid, sprite), CoronaLayer,
                Angle.FromDegrees(-(time * (5f + 24f * visuals.Stress)) % 360f));
            var coronaScale = ringScale * (1f + 0.04f * visuals.Expansion);
            _sprite.LayerSetScale((uid, sprite), CoronaLayer, new Vector2(coronaScale, coronaScale));
        }

        if (visuals.CoreRunning && _sprite.LayerExists((uid, sprite), ShockwaveLayer))
        {
            var cycle = MathF.Max(1.1f, 3.4f - 2.4f * visuals.Stress);
            var phase = time % cycle / cycle;
            var waveScale = ringScale * (0.75f + 1.6f * phase);
            var waveAlpha = (1f - phase) * (1f - phase) * (0.45f + 0.35f * visuals.Stress);
            _sprite.LayerSetColor((uid, sprite), ShockwaveLayer, visuals.GlowColor.WithAlpha(waveAlpha));
            _sprite.LayerSetScale((uid, sprite), ShockwaveLayer, new Vector2(waveScale, waveScale));
        }

        if (!visuals.SparkVisible)
            return;

        var sparkScale = 1.1f + 0.5f * visuals.Stress;
        var sparkRadius = 2.0f * ringScale;
        var sparkAngle = time * (0.7f + 2.2f * visuals.Stress);
        var sparkColor = visuals.GlowColor.WithAlpha(0.55f + 0.45f * visuals.Stress);
        var first = new Vector2(MathF.Cos(sparkAngle), MathF.Sin(sparkAngle)) * sparkRadius;
        var second = new Vector2(MathF.Cos(sparkAngle + MathF.PI), MathF.Sin(sparkAngle + MathF.PI)) * sparkRadius;

        if (_sprite.LayerExists((uid, sprite), SparkALayer))
        {
            _sprite.LayerSetColor((uid, sprite), SparkALayer, sparkColor);
            _sprite.LayerSetScale((uid, sprite), SparkALayer, new Vector2(sparkScale, sparkScale));
            _sprite.LayerSetOffset((uid, sprite), SparkALayer, first);
        }

        if (_sprite.LayerExists((uid, sprite), SparkBLayer))
        {
            _sprite.LayerSetColor((uid, sprite), SparkBLayer, sparkColor.WithAlpha(sparkColor.A * 0.7f));
            _sprite.LayerSetScale((uid, sprite), SparkBLayer, new Vector2(sparkScale * 0.8f, sparkScale * 0.8f));
            _sprite.LayerSetOffset((uid, sprite), SparkBLayer, second);
        }
    }

    private void RefreshProfile(EntityUid uid, ContainmentCoreComponent core, SpriteComponent sprite,
        ContainmentCoreVisualsComponent visuals)
    {
        var shown = core.IsRunning || core.Expansion > 1f;
        var expansion = Math.Clamp(core.Expansion / 200f, 0f, 1f);
        var heat = Math.Clamp((core.Temperature - 293f) / 500f, 0f, 1f);
        var stress = core.IsRunning ? Math.Clamp(1f - core.Stability / 100f, 0f, 1f) : 0.65f;
        var danger = core.State is ContainmentCoreState.ContainmentFailure or ContainmentCoreState.Meltdown;
        var sparkVisible = shown && core.IsRunning && (stress > 0.15f || danger);

        var key = HashCode.Combine(
            (int)core.State,
            core.IsRunning,
            shown,
            sparkVisible,
            Bucket(expansion),
            Bucket(heat),
            Bucket(stress));

        if (key == visuals.ProfileKey)
        {
            if (shown && !_animation.HasRunningAnimation(uid, ContainmentCoreVisualsComponent.AnimationKey))
                PlayClip(uid);

            return;
        }

        visuals.ProfileKey = key;
        visuals.Shown = shown;
        visuals.CoreRunning = core.IsRunning;
        visuals.SparkVisible = sparkVisible;
        visuals.Danger = danger;
        visuals.Expansion = expansion;
        visuals.Heat = heat;
        visuals.Stress = stress;

        for (var layer = HaloLayer; layer <= SparkBLayer; layer++)
        {
            if (_sprite.LayerExists((uid, sprite), layer))
                _sprite.LayerSetVisible((uid, sprite), layer, shown);
        }

        if (!shown)
        {
            if (_animation.HasRunningAnimation(uid, ContainmentCoreVisualsComponent.AnimationKey))
                _animation.Stop(uid, null, ContainmentCoreVisualsComponent.AnimationKey);

            return;
        }

        var ringColor = RingColor(core.State);
        var glowColor = Color.InterpolateBetween(ringColor, HotColor, heat * 0.5f);
        visuals.RingColor = ringColor;
        visuals.GlowColor = glowColor;

        var (baseScale, _, speed) = core.State switch
        {
            ContainmentCoreState.Initialization => (0.75f, 0.02f, 2f),
            ContainmentCoreState.Nominal => (1.0f, 0.02f, 2f),
            ContainmentCoreState.Overload or ContainmentCoreState.Unstable => (1.12f, 0.05f, 4f),
            ContainmentCoreState.Expanding => (1.4f, 0.08f, 5f),
            ContainmentCoreState.Compressing => (0.8f, 0.07f, 8f),
            ContainmentCoreState.ContainmentFailure or ContainmentCoreState.Meltdown => (1.55f, 0.1f, 10f),
            _ => (1.0f, 0.02f, 2f),
        };

        visuals.BeatSpeed = speed;
        var swell = 1f + 0.18f * expansion;
        visuals.CoreScale = baseScale * swell;

        // Пульс ядра уже в кадрах RSI. Масштаб от расширения ставим один раз на профиль.
        _sprite.LayerSetScale((uid, sprite), CoreLayer, new Vector2(visuals.CoreScale, visuals.CoreScale));

        (visuals.RingBase, visuals.RingPulse, visuals.RingSpeed) = core.State switch
        {
            ContainmentCoreState.Initialization => (0.85f, 0.015f, 1.5f),
            ContainmentCoreState.Nominal => (1.0f, 0.02f, 2f),
            ContainmentCoreState.Overload or ContainmentCoreState.Unstable => (1.08f, 0.04f, 3.5f),
            ContainmentCoreState.Expanding => (1.2f, 0.06f, 4.5f),
            ContainmentCoreState.Compressing => (0.9f, 0.05f, 7f),
            ContainmentCoreState.ContainmentFailure or ContainmentCoreState.Meltdown => (1.3f, 0.08f, 9f),
            _ => (1.0f, 0.02f, 2f),
        };

        visuals.SpinSpeed = core.State switch
        {
            ContainmentCoreState.Initialization => 8f,
            ContainmentCoreState.Nominal => 12f,
            ContainmentCoreState.Overload or ContainmentCoreState.Unstable => 25f,
            ContainmentCoreState.Expanding => 40f,
            ContainmentCoreState.Compressing => -60f,
            ContainmentCoreState.ContainmentFailure or ContainmentCoreState.Meltdown => 90f,
            _ => 12f,
        };

        if (_sprite.LayerExists((uid, sprite), AccretionLayer))
            _sprite.LayerSetColor((uid, sprite), AccretionLayer, ringColor);

        if (_sprite.LayerExists((uid, sprite), OuterAccretionLayer))
            _sprite.LayerSetColor((uid, sprite), OuterAccretionLayer, ringColor.WithAlpha(0.32f + 0.18f * stress));

        if (_sprite.LayerExists((uid, sprite), SparkALayer))
            _sprite.LayerSetVisible((uid, sprite), SparkALayer, sparkVisible);

        if (_sprite.LayerExists((uid, sprite), SparkBLayer))
            _sprite.LayerSetVisible((uid, sprite), SparkBLayer, sparkVisible);

        if (_sprite.LayerExists((uid, sprite), ShockwaveLayer))
            _sprite.LayerSetVisible((uid, sprite), ShockwaveLayer, core.IsRunning);

        visuals.LightEnergy = 8.7f + heat * 3f;

        if (core.IsRunning && TryComp<PointLightComponent>(uid, out var light))
            _light.SetEnergy(uid, visuals.LightEnergy, light);

        if (!_animation.HasRunningAnimation(uid, ContainmentCoreVisualsComponent.AnimationKey))
            PlayClip(uid);
    }

    private void PlayClip(EntityUid uid)
    {
        var animation = new Animation
        {
            Length = ClipLength,
            AnimationTracks = { new ContainmentCoreVisualTrack() },
        };

        _animation.Play(uid, animation, ContainmentCoreVisualsComponent.AnimationKey);
    }

    private static int Bucket(float value)
    {
        return (int)MathF.Round(Math.Clamp(value, 0f, 1f) * 10f);
    }

    private static Color RingColor(ContainmentCoreState state)
    {
        return state switch
        {
            ContainmentCoreState.Initialization => InitializationRingColor,
            ContainmentCoreState.Nominal => NominalRingColor,
            ContainmentCoreState.Overload or ContainmentCoreState.Unstable => OverloadRingColor,
            ContainmentCoreState.Expanding => ExpandingRingColor,
            ContainmentCoreState.Compressing => CompressingRingColor,
            ContainmentCoreState.ContainmentFailure or ContainmentCoreState.Meltdown => FailureRingColor,
            _ => Color.White,
        };
    }
}
