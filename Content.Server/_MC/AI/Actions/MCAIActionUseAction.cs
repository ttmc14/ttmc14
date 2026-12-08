using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Server._MC.AI.Hive;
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
    public MCAIHiveOrder? HiveOrder;

    [DataField]
    public bool? Toggled;

    [ViewVariables]
    public TimeSpan RetryAt;

    [ViewVariables]
    public bool Raised;
}

public sealed partial class MCAIActionUseSystem : MCAIActionSystem<MCAIActionUse>
{
    [Dependency] private readonly MCAIHiveSystem _hive = null!;
    [Dependency] private readonly SharedXenoConstructionSystem _construction = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;

    [Dependency] private readonly IGameTiming _timing = null!;

    private EntityQuery<EntityTargetActionComponent> _entityTargetQuery;
    private EntityQuery<WorldTargetActionComponent> _worldTargetQuery;

    public override void Initialize()
    {
        base.Initialize();

        _entityTargetQuery = GetEntityQuery<EntityTargetActionComponent>();
        _worldTargetQuery = GetEntityQuery<WorldTargetActionComponent>();
    }

    protected override void OnActionStartup(Entity<MCAIAgentComponent> entity, ref MCAIActionStartupEvent<MCAIActionUse> args)
    {
        args.Action.Raised = false;
    }

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity, MCAIActionUse action, float frameTime)
    {
        if (action.Raised)
            return HasComp<ActiveDoAfterComponent>(entity) ? MCAIActionStatus.Running : MCAIActionStatus.Finished;

        if (HasComp<ActiveDoAfterComponent>(entity))
            return MCAIActionStatus.Running;

        if (FindActionEntity(entity, action.ActionPrototype) is not { } ability || !_actions.ValidAction(ability))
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

            if (action.ResinStructure is { } choice && (!TryComp<XenoConstructionComponent>(entity, out var builder) ||
                !_construction.TrySelectStructure((entity, builder), choice)))
                return Defer(action);

            world.Target = coordinates;
            world.Entity = null;
        }
        else if (!SetTarget(entity, ability, target))
            return Defer(action);

        _actions.PerformAction(entity.Owner, ability, ev, predicted: false);
        if (HasComp<ActiveDoAfterComponent>(entity))
        {
            action.Raised = true;
            return MCAIActionStatus.Running;
        }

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
               FindActionEntity(entity, action.ActionPrototype) is { } ability &&
               action.Toggled != ability.Comp.Toggled && _actions.ValidAction(ability) &&
               CanUse(entity, ability, null);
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
