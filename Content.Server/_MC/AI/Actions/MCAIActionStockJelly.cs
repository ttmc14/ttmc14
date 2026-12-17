using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly.Components;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly.Events;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._RMC14.Actions;
using Content.Shared._RMC14.Xenonids.Plasma;
using Content.Shared.ActionBlocker;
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
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly ActionBlockerSystem _blocker = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hives = null!;
    [Dependency] private readonly SharedHandsSystem _hands = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;
    [Dependency] private readonly SharedRMCActionsSystem _rmcActions = null!;

    /// <summary>
    /// Checks whether the builder can deliver held jelly or produce it with its own ability.
    /// </summary>
    internal bool CanStock(EntityUid uid)
    {
        if (!_hives.HasHive(uid) || !_blocker.CanInteract(uid, null))
            return false;

        return _hands.GetActiveItem(uid) is { } held
            ? HasComp<MCXenoResinJellyComponent>(held) && _hands.CanDrop(uid, held)
            : _hands.GetActiveHand(uid) is not null && GetAbility(uid) is not null;
    }

    protected override bool OnCanExecute(Entity<MCAIAgentComponent> entity, MCAIActionStockJelly action)
    {
        return CanStock(entity);
    }

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity,
        MCAIActionStockJelly action, float frameTime)
    {
        if (!MCAISystem.AllowsWork(entity.Comp.Memory) || !CanStock(entity))
            return MCAIActionStatus.Failed;

        EntityCoordinates? destination = null;
        if (entity.Comp.Memory.ContainerTryGet<EntityCoordinates>(action.DestinationKey, out var site))
        {
            if (!Ai.IsOnWorkTile(entity, site))
                return MCAIActionStatus.Failed;

            destination = site;
        }

        TryCreate(entity);

        return _hands.GetActiveItem(entity.Owner) is { } held && HasComp<MCXenoResinJellyComponent>(held) &&
               _hands.TryDrop(entity.Owner, held, destination) ? MCAIActionStatus.Finished : MCAIActionStatus.Failed;
    }

    internal bool CanProduceForRescue(Entity<MCAIAgentComponent> agent)
    {
        if (_hands.GetActiveItem(agent.Owner) is not null || _hands.GetActiveHand(agent.Owner) is null ||
            GetAbility(agent) is not { } create)
            return false;

        // A cancelled heal temporarily clears HealReady while the agent waits to retry.
        if (!agent.Comp.Memory.StateHas("WoundedAlly") ||
            !TryComp<XenoActionPlasmaComponent>(create, out var cost))
            return true;

        foreach (var action in agent.Comp.Actions)
        {
            if (action is not MCAIActionUse use || !use.Effects.GetValueOrDefault("HealAlly"))
                continue;

            foreach (var button in _actions.GetActions(agent.Owner))
            {
                if (button.Comp.Cooldown is null && MetaData(button).EntityPrototype?.ID == use.ActionPrototype.Id &&
                    TryComp<XenoActionPlasmaComponent>(button, out var heal) && _plasma.HasPlasma(agent, heal.Cost))
                    return _plasma.HasPlasma(agent, cost.Cost + heal.Cost);
            }
        }

        return true;
    }

    internal void TryCreate(EntityUid uid)
    {
        if (_hands.GetActiveItem(uid) is null && GetAbility(uid) is { } ability)
        {
            _actions.PerformAction(uid, ability, predicted: false);
        }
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
