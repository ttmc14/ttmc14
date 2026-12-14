using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly.Components;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly.Events;
using Content.Shared._RMC14.Atmos;
using Content.Shared.ActionBlocker;
using Content.Shared.DoAfter;
using Content.Shared.Mobs.Systems;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.Containers;

namespace Content.Server._MC.AI.Actions;

public sealed partial class MCAIActionUseJelly : MCAIAction<MCAIActionUseJelly>
{
    [DataField(required: true)]
    public string TargetKey = string.Empty;

    [DataField]
    public bool AidAlly;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool Started;
}

public sealed class MCAIActionUseJellySystem : MCAIActionSystem<MCAIActionUseJelly>
{
    private const float UseRange = 1.4f;

    [Dependency] private readonly MCAIFireHazardSystem _hazards = null!;
    [Dependency] private readonly MCAIActionStockJellySystem _stock = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;
    [Dependency] private readonly SharedRMCFlammableSystem _flammable = null!;
    [Dependency] private readonly ActionBlockerSystem _blocker = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly MCXenoResinJellySystem _jelly = null!;
    [Dependency] private readonly SharedContainerSystem _containers = null!;
    [Dependency] private readonly SharedHandsSystem _hands = null!;

    private readonly HashSet<Entity<MCXenoResinJellyComponent>> _nearbyJelly = [];

    internal EntityUid? FindJelly(EntityUid user, EntityUid? recipient = null, EntityUid? previous = null)
    {
        var target = recipient ?? user;
        if (Count<MCXenoResinJellyComponent>() == 0 || !CanApplyJelly(user, target))
            return null;

        if (previous is { } cached && TryComp<MCXenoResinJellyComponent>(cached, out var known) &&
            IsUsable(user, target, (cached, known)))
            return cached;

        if (_hands.GetActiveItem(user) is { } held && TryComp<MCXenoResinJellyComponent>(held, out var jelly) &&
            _jelly.CanApply((held, jelly), user, target))
            return held;

        _lookup.GetEntitiesInRange(Transform(user).Coordinates, UseRange, _nearbyJelly, LookupFlags.Uncontained);
        EntityUid? selected = null;
        foreach (var item in _nearbyJelly)
        {
            if (!IsUsable(user, target, item))
                continue;

            selected = item.Owner;
            break;
        }

        _nearbyJelly.Clear();
        return selected;
    }

    protected override bool OnCanExecute(Entity<MCAIAgentComponent> entity, MCAIActionUseJelly action)
    {
        if (action.AidAlly)
        {
            return entity.Comp.Memory.ContainerTryGet<EntityUid>(action.TargetKey, out var ally) &&
                   !TerminatingOrDeleted(ally) && _flammable.IsOnFire(ally) &&
                   (FindJelly(entity, ally) is not null || _stock.CanProduceForRescue(entity));
        }

        return TryGetJelly(entity, action, out _);
    }

    protected override void OnActionStartup(Entity<MCAIAgentComponent> entity,
        ref MCAIActionStartupEvent<MCAIActionUseJelly> args)
    {
        args.Action.Started = false;
    }

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity,
        MCAIActionUseJelly action, float frameTime)
    {
        if (action.Started)
            return MCAIActionStatus.Finished;

        if (action.AidAlly)
            return Rescue(entity, action);

        if (!TryGetJelly(entity, action, out var item) || !_jelly.TryApply(item, entity, entity))
            return MCAIActionStatus.Failed;

        action.Started = true;
        return MCAIActionStatus.Running;
    }

    private MCAIActionStatus Rescue(Entity<MCAIAgentComponent> entity, MCAIActionUseJelly action)
    {
        if (!entity.Comp.Memory.ContainerTryGet<EntityUid>(action.TargetKey, out var ally) ||
            TerminatingOrDeleted(ally) || _mobs.IsDead(ally) || !_flammable.IsOnFire(ally) ||
            !Ai.InReach(entity, ally, UseRange) || !CanApplyJelly(entity, ally))
            return MCAIActionStatus.Failed;

        foreach (var helper in _lookup.GetEntitiesInRange<ActiveDoAfterComponent>(Transform(ally).Coordinates,
                     UseRange + 0.5f, LookupFlags.Uncontained))
        {
            if (_doAfter.GetRunningDoAfter(helper.Owner)?.Args is
                { Event: MCXenoResinJellyConsumeDoAfterEvent, Target: { } target } && target == ally)
                return MCAIActionStatus.Finished;
        }

        var item = FindJelly(entity, ally);
        if (item is null && _stock.CanProduceForRescue(entity))
        {
            _stock.TryCreate(entity);
            item = FindJelly(entity, ally);
        }

        if (item is not { } uid || !TryComp<MCXenoResinJellyComponent>(uid, out var jelly) ||
            !_jelly.TryApply((uid, jelly), entity, ally))
            return MCAIActionStatus.Failed;

        action.Started = true;
        return MCAIActionStatus.Running;
    }

    private bool TryGetJelly(Entity<MCAIAgentComponent> entity, MCAIActionUseJelly action,
        out Entity<MCXenoResinJellyComponent> item)
    {
        item = default;
        if (!CanApplyJelly(entity, entity) ||
            !entity.Comp.Memory.ContainerTryGet<EntityUid>(action.TargetKey, out var uid) ||
            !TryComp<MCXenoResinJellyComponent>(uid, out var jelly) || !IsUsable(entity, entity, (uid, jelly)))
            return false;

        item = (uid, jelly);
        return true;
    }

    private bool CanApplyJelly(EntityUid user, EntityUid target)
    {
        return !_hazards.IsProtected(target) && !_hazards.IsStandingInFire(user) &&
               _hands.GetActiveHand(user) is not null && _blocker.CanInteract(user, target);
    }

    private bool IsUsable(EntityUid user, EntityUid target, Entity<MCXenoResinJellyComponent> item)
    {
        return !TerminatingOrDeleted(item) && _jelly.CanApply(item, user, target) &&
            (_hands.GetActiveItem(user) == item.Owner ||
             !_containers.IsEntityOrParentInContainer(item) && Ai.InReach(user, item, UseRange));
    }
}
