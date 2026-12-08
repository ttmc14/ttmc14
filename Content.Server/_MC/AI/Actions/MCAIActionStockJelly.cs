using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly.Components;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly.Events;
using Content.Shared._RMC14.Actions;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.Map;

namespace Content.Server._MC.AI.Actions;

public sealed partial class MCAIActionStockJelly : MCAIAction<MCAIActionStockJelly>
{
    [DataField(required: true)]
    public string DestinationKey = string.Empty;
}

public sealed class MCAIActionStockJellySystem : MCAIActionSystem<MCAIActionStockJelly>
{
    [Dependency] private readonly SharedHandsSystem _hands = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;
    [Dependency] private readonly SharedRMCActionsSystem _rmcActions = null!;

    /// <summary>
    /// Checks whether the builder can deliver held jelly or produce it with its own ability.
    /// </summary>
    public bool CanStock(EntityUid uid)
    {
        return _hands.GetActiveItem(uid) is { } held
            ? HasComp<MCXenoResinJellyComponent>(held)
            : _hands.GetActiveHand(uid) is not null && GetAbility(uid) is not null;
    }

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity,
        MCAIActionStockJelly action, float frameTime)
    {
        if (!entity.Comp.Memory.ContainerTryGet<EntityCoordinates>(action.DestinationKey, out var site) ||
            !Ai.IsOnWorkTile(entity, site))
            return MCAIActionStatus.Failed;

        if (_hands.GetActiveItem(entity.Owner) is null && GetAbility(entity.Owner) is { } ability)
        {
            _actions.PerformAction(entity.Owner, ability, predicted: false);
        }

        return _hands.GetActiveItem(entity.Owner) is { } held && HasComp<MCXenoResinJellyComponent>(held) &&
               _hands.TryDrop(entity.Owner, held, site) ? MCAIActionStatus.Finished : MCAIActionStatus.Failed;
    }

    private Entity<ActionComponent>? GetAbility(EntityUid uid)
    {
        foreach (var ability in _rmcActions.GetActionsWithEvent<MCXenoCreateResinJellyActionEvent>(uid))
        {
            if (_actions.ValidAction(ability) && _rmcActions.CanUseActionPopup(uid, ability, uid))
                return ability;
        }

        return null;
    }
}
