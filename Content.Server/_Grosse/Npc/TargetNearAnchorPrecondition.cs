using Content.Server.NPC;
using Content.Server.NPC.HTN;
using Content.Server.NPC.HTN.Preconditions;
using Robust.Shared.Map;

namespace Content.Server._Grosse.Npc;

/// <summary>
/// The attack target has to stay inside the leash around <see cref="NPCBlackboard.FollowTarget"/>.
/// A missing or non-positive range does not block the branch.
/// </summary>
public sealed partial class TargetNearAnchorPrecondition : HTNPrecondition
{
    [Dependency] private IEntityManager _entManager = default!;
    private SharedTransformSystem _transform = default!;

    [DataField(required: true)]
    public string TargetKey = default!;

    [DataField(required: true)]
    public string RangeKey = default!;

    public override void Initialize(IEntitySystemManager sysManager)
    {
        base.Initialize(sysManager);
        _transform = sysManager.GetEntitySystem<SharedTransformSystem>();
    }

    public override bool IsMet(NPCBlackboard blackboard)
    {
        var range = blackboard.GetValueOrDefault<float>(RangeKey, _entManager);
        if (range <= 0f)
            return true;

        if (!blackboard.TryGetValue<EntityCoordinates>(NPCBlackboard.FollowTarget, out var anchor, _entManager)
            || !anchor.IsValid(_entManager))
            return false;

        if (!blackboard.TryGetValue<EntityUid>(TargetKey, out var target, _entManager)
            || !_entManager.TryGetComponent<TransformComponent>(target, out var targetXform))
            return false;

        return _transform.InRange(anchor, targetXform.Coordinates, range);
    }
}
