using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Server._MC.Xeno.Hive.Planning;
using Content.Shared._MC.AI.Modules;
using Content.Shared._RMC14.Actions;
using Content.Shared._RMC14.Xenonids.Construction;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Actions.Events;
using Content.Shared.DoAfter;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using ActionDoAfter = Content.Shared.DoAfter.DoAfter;

namespace Content.Server._MC.AI.Actions;

public sealed partial class MCAIActionUse : MCAIAction<MCAIActionUse>
{
    [DataField(required: true)]
    public EntProtoId ActionPrototype;

    [DataField]
    public string TargetKey = string.Empty;

    [DataField]
    public string? AtTargetKey;

    [DataField]
    public string? WorldTargetKey;

    [DataField]
    public EntProtoId? ResinStructure;

    [DataField]
    public MCHiveOrder? HiveOrder;

    [DataField]
    public bool? Toggled;

    [ViewVariables]
    public TimeSpan RetryAt;

    [ViewVariables]
    public ActionDoAfter? PendingDoAfter;
}

public sealed partial class MCAIActionUseSystem : MCAIActionSystem<MCAIActionUse>
{
    [Dependency] private readonly MCHivePlanningSystem _hive = null!;
    [Dependency] private readonly SharedXenoConstructionSystem _construction = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;

    [Dependency] private readonly IGameTiming _timing = null!;

    private EntityQuery<EntityTargetActionComponent> _entityTargetQuery;
    private EntityQuery<WorldTargetActionComponent> _worldTargetQuery;

    public override void Initialize()
    {
        base.Initialize();

        _entityTargetQuery = GetEntityQuery<EntityTargetActionComponent>();
        _worldTargetQuery = GetEntityQuery<WorldTargetActionComponent>();
    }

    protected override void OnActionShutdown(Entity<MCAIAgentComponent> entity,
        ref MCAIActionShutdownEvent<MCAIActionUse> args)
    {
        var action = args.Action;
        if (action.PendingDoAfter is { Completed: false })
            Defer(action);

        action.PendingDoAfter = null;
    }

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity,
        MCAIActionUse action, float frameTime)
    {
        if (action.PendingDoAfter is { } pending)
        {
            if (!pending.Cancelled && !pending.Completed)
                return MCAIActionStatus.Running;

            action.PendingDoAfter = null;
            return pending.Cancelled || action.HiveOrder is not null && !pending.Args.Event.Handled
                ? Defer(action) : MCAIActionStatus.Finished;
        }

        if (_doAfter.GetRunningDoAfter(entity) is not null)
            return MCAIActionStatus.Running;

        if (action.RetryAt > _timing.CurTime)
            return MCAIActionStatus.Failed;

        if (FindActionEntity(entity, GetActionPrototype(entity, action)) is not { } ability ||
            !_actions.ValidAction(ability))
            return MCAIActionStatus.Failed;

        if (action.Toggled == ability.Comp.Toggled)
            return MCAIActionStatus.Finished;

        EntityUid? target = null;
        if (!string.IsNullOrEmpty(action.TargetKey))
        {
            if (!entity.Comp.Memory.ContainerTryGet<EntityUid>(action.TargetKey, out var uid))
                return MCAIActionStatus.Failed;

            target = uid;
        }

        if (action.AtTargetKey is { } key &&
            (!entity.Comp.Memory.ContainerTryGet<EntityCoordinates>(key, out var site) ||
             !Ai.IsOnWorkTile(entity, site)))
            return MCAIActionStatus.Failed;

        if (action.HiveOrder is { } order &&
            (!_hive.TryGetOrder(entity, order, out var member) ||
             (action.WorldTargetKey ?? action.AtTargetKey) is not { } siteKeyToUse ||
             !entity.Comp.Memory.ContainerTryGet<EntityCoordinates>(siteKeyToUse, out var plannedSite) ||
             plannedSite != member.Destination))
            return MCAIActionStatus.Failed;

        if (!CanUse(entity, ability, target))
            return Defer(action);

        var ev = _actions.GetEvent(ability);
        if (ev is null)
            return Defer(action);

        if (action.WorldTargetKey is { } worldKey)
        {
            if (ev is not WorldTargetActionEvent world || !_worldTargetQuery.TryComp(ability, out var worldAction) ||
                !entity.Comp.Memory.ContainerTryGet<EntityCoordinates>(worldKey, out var coordinates) ||
                !_actions.ValidateWorldTarget(entity, coordinates, (ability, worldAction)))
                return Defer(action);

            if (action.ResinStructure is { } choice)
            {
                if (action.HiveOrder is { } structureOrder)
                {
                    choice = _hive.GetBuildStructure(entity, structureOrder, choice);
                }

                if (!TryComp<XenoConstructionComponent>(entity, out var builder) ||
                    !_construction.TrySelectStructure((entity, builder), choice))
                    return Defer(action);
            }

            world.Target = coordinates;
            world.Entity = null;
        }
        else if (!SetTarget(entity, ability, target))
            return Defer(action);

        _actions.PerformAction(entity.Owner, ability, ev, predicted: false);
        action.PendingDoAfter = _doAfter.GetRunningDoAfter(entity);
        if (action.PendingDoAfter is not null)
            return MCAIActionStatus.Running;

        if (ev.Handled)
            return MCAIActionStatus.Finished;

        if (action.AtTargetKey is { } siteKey &&
            entity.Comp.Memory.ContainerTryGet<EntityCoordinates>(action.WorldTargetKey ?? siteKey, out var failedSite))
        {
            var failed = new MCAIDestinationFailedEvent(failedSite);
            RaiseLocalEvent(entity, ref failed);
        }

        return Defer(action);
    }

    private MCAIActionStatus Defer(MCAIActionUse action)
    {
        action.RetryAt = _timing.CurTime + TimeSpan.FromSeconds(2);
        return MCAIActionStatus.Failed;
    }

    private bool SetTarget(EntityUid agent, EntityUid ability, EntityUid? target)
    {
        if (!_entityTargetQuery.TryComp(ability, out var entityAction) &&
            !_worldTargetQuery.HasComp(ability))
            return true;

        if (target is not { } uid)
            return false;

        if (entityAction is not null && !_actions.ValidateEntityTarget(agent, uid, (ability, entityAction)))
            return false;

        if (_worldTargetQuery.TryComp(ability, out var worldAction) &&
            !_actions.ValidateWorldTarget(agent, Transform(uid).Coordinates, (ability, worldAction)))
            return false;

        return _actions.SetEventTarget(ability, uid);
    }

    protected override bool OnCanExecute(Entity<MCAIAgentComponent> entity, MCAIActionUse action)
    {
        return action.RetryAt <= _timing.CurTime &&
               FindActionEntity(entity, GetActionPrototype(entity, action)) is { } ability &&
               action.Toggled != ability.Comp.Toggled && _actions.ValidAction(ability) &&
               CanUse(entity, ability, null);
    }

    private EntProtoId GetActionPrototype(EntityUid uid, MCAIActionUse action)
    {
        return action.HiveOrder == MCHiveOrder.BuildWell ? _hive.GetWellAction(uid) : action.ActionPrototype;
    }

    private bool CanUse(EntityUid agent, EntityUid ability, EntityUid? target)
    {
        var attempt = new ActionAttemptEvent(agent);
        RaiseLocalEvent(ability, ref attempt);
        if (attempt.Cancelled)
            return false;

        var rmcAttempt = new RMCActionUseAttemptEvent(agent, target);
        RaiseLocalEvent(ability, ref rmcAttempt);
        return !rmcAttempt.Cancelled;
    }

    private Entity<ActionComponent>? FindActionEntity(Entity<MCAIAgentComponent> entity, EntProtoId proto)
    {
        foreach (var action in _actions.GetActions(entity))
        {
            var meta = MetaData(action);
            if (meta.EntityPrototype?.ID == (string) proto)
                return action;
        }

        return null;
    }
}
