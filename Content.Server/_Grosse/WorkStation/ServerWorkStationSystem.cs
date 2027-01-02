using Content.Shared._Grosse.WorkStation;
using Content.Shared.Stacks;
using Content.Shared.Tag;
using Robust.Shared.Utility;

namespace Content.Server._Grosse.WorkStation;
public sealed partial class ServerWorkStationSystem : WorkStationSystem
{
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private SharedStackSystem _stack = default!;

    protected override void OnCraftComplete(Entity<WorkStationComponent> ent, ref CraftCompleteEvent args)
    {
        if (args.Cancelled)
            return;

        var recipe = ProtoMan.Index(args.Recipe);

        ent.Comp.DoAfter = null;

        foreach (var (result, count) in recipe.Result)
        {
            for (int i = 0; i < count; i++)
            {
                Spawn(result, _transform.GetMapCoordinates(ent));
            }
        }

        // Remove ingredients
        foreach (var (stack, count) in recipe.Ingredients.Stacks)
        {
            var curCount = count;
            while (curCount > 0)
            {
                if (ent.Comp.Storage.ContainedEntities.TryFirstOrNull(i => TryComp<StackComponent>(i, out var stackComp) && stackComp.StackTypeId == stack, out var element))
                {
                    var stackComp = Comp<StackComponent>(element.Value);

                    var stackCount = stackComp.Count;
                    _stack.SetCount((element.Value, stackComp), stackComp.Count - curCount);
                    curCount -= stackCount;
                }
            }
        }

        foreach (var (proto, count) in recipe.Ingredients.Prototypes)
        {
            for (int i = 0; i < count; i++)
            {
                if (ent.Comp.Storage.ContainedEntities.TryFirstOrNull(i => MetaData(i).EntityPrototype! == proto, out var element))
                    Del(element);
            }
        }

        foreach (var (tag, count) in recipe.Ingredients.Tags)
        {
            for (int i = 0; i < count; i++)
            {
                if (ent.Comp.Storage.ContainedEntities.TryFirstOrNull(i => _tag.HasTag(ent, tag), out var element))
                    Del(element);
            }
        }
    }
}

