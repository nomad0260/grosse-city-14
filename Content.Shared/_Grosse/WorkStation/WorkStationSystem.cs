using Content.Shared.DoAfter;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Tag;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using System.Linq;

namespace Content.Shared._Grosse.WorkStation;
public abstract partial class WorkStationSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<WorkStationComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<WorkStationComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<WorkStationComponent, GetVerbsEvent<Verb>>(OnVerb);
        SubscribeLocalEvent<WorkStationComponent, EntRemovedFromContainerMessage>(OnRemovedFromContainer);
        SubscribeLocalEvent<WorkStationComponent, CraftCompleteEvent>(OnCraftComplete);
    }

    private void OnInit(Entity<WorkStationComponent> ent, ref ComponentInit args)
    {
        ent.Comp.Storage = _container.EnsureContainer<Container>(ent, ent.Comp.ContainerId);
    }
    private void OnMapInit(Entity<WorkStationComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.Recipes = ent.Comp.Recipes.OrderByDescending(x => _prototypeManager.Index(x).IngredientCount()).ToList();
    }

    private void OnVerb(Entity<WorkStationComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (args.Hands == null || !args.CanAccess || !args.CanInteract)
            return;

        var user = args.User;

        var verb = new Verb()
        {
            Text = Loc.GetString("verb-start-craft"),
            Act = () => Craft(ent, user)
        };

        args.Verbs.Add(verb);
    }

    private void OnRemovedFromContainer(Entity<WorkStationComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (ent.Comp.ContainerId != null && ent.Comp.ContainerId != args.Container.ID)
            return;

        if (ent.Comp.DoAfter != null)
        {
            // We don’t want any unforeseen consequences.
            _doAfter.Cancel(ent.Comp.DoAfter.Value);
            ent.Comp.DoAfter = null;
        }
    }

    protected void Craft(Entity<WorkStationComponent> ent, EntityUid user)
    {
        Dictionary<EntProtoId, int> prototypes = [];
        Dictionary<ProtoId<TagPrototype>, int> tags = [];
        Dictionary<ProtoId<StackPrototype>, int> stacks = [];

        foreach (var contained in ent.Comp.Storage.ContainedEntities.ToArray())
        {
            if (TryComp<StackComponent>(contained, out var stack))
            {
                if (!stacks.TryAdd(stack.StackTypeId, stack.Count))
                    stacks[stack.StackTypeId] += stack.Count;
            }

            if (TryComp<TagComponent>(contained, out var tag))
            {
                foreach (var tagId in tag.Tags)
                {
                    if (!tags.TryAdd(tagId, 1))
                        tags[tagId]++;
                }
            }

            var proto = MetaData(contained).EntityPrototype;
            if (proto != null)
            {
                if (!prototypes.TryAdd(proto, 1))
                    prototypes[proto]++;
            }
        }

        var recipe = GetRecipe(ent.Comp.Recipes, prototypes, tags, stacks);

        if (recipe == null)
        {
            _popup.PopupClient(Loc.GetString(ent.Comp.CraftFailedPopup), user, user, PopupType.Medium);
            return;
        }

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, recipe.DoAfter, new CraftCompleteEvent(recipe), ent, ent)
        {
            NeedHand = true,
            BreakOnMove = true,
            BreakOnWeightlessMove = true,
            RequireCanInteract = true,
            BlockDuplicate = true
        }, out ent.Comp.DoAfter);
    }

    protected virtual void OnCraftComplete(Entity<WorkStationComponent> ent, ref CraftCompleteEvent args)
    {
        ent.Comp.DoAfter = null;
    }

    private WorkStationRecipePrototype? GetRecipe(List<ProtoId<WorkStationRecipePrototype>> recipes, Dictionary<EntProtoId, int> prototypes, Dictionary<ProtoId<TagPrototype>, int> tags, Dictionary<ProtoId<StackPrototype>, int> stacks)
    {
        foreach (var recipeId in recipes)
        {
            var recipe = _prototypeManager.Index(recipeId);

            // Check that all the items are present in the required quantity.
            if (recipe.Ingredients.Prototypes.All(i => prototypes.ContainsKey(i.Key) && prototypes[i.Key] >= i.Value) &&
               recipe.Ingredients.Tags.All(i => tags.ContainsKey(i.Key) && tags[i.Key] >= i.Value) &&
               recipe.Ingredients.Stacks.All(i => stacks.ContainsKey(i.Key) && stacks[i.Key] >= i.Value))
            {
                return recipe;
            }
        }
        return null;
    }
}

