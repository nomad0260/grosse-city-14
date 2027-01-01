using Robust.Client.Animations;

namespace Content.Client._Grosse.Containment;

/// <summary>
/// Кадр движения ядра. Готовые треки не умеют поворот отдельного слоя,
/// поэтому слой двигает система, а время и паузу ведёт <c>AnimationPlayerSystem</c>.
/// </summary>
public sealed class ContainmentCoreVisualTrack : AnimationTrack
{
    private ContainmentCoreVisualizerSystem? _visualizer;

    public override (int KeyFrameIndex, float FramePlayingTime) InitPlayback()
    {
        return (0, 0f);
    }

    public override (int KeyFrameIndex, float FramePlayingTime) AdvancePlayback(
        object context,
        int prevKeyFrameIndex,
        float prevPlayingTime,
        float frameTime)
    {
        _visualizer ??= IoCManager.Resolve<IEntityManager>().System<ContainmentCoreVisualizerSystem>();
        _visualizer.Advance((EntityUid)context, frameTime);
        return (0, prevPlayingTime + frameTime);
    }
}
