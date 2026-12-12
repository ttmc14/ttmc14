using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly.Components;
using Content.Shared.ActionBlocker;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.Containers;

namespace Content.Server._MC.AI.Actions;

public sealed partial class MCAIActionUseJelly : MCAIAction<MCAIActionUseJelly>
{
    [DataField(required: true)]
    public string TargetKey = string.Empty;

    [ViewVariables]
    public bool Started;
}

public sealed class MCAIActionUseJellySystem : MCAIActionSystem<MCAIActionUseJelly>
{
    private const float UseRange = 1.4f;

    [Dependency] private readonly ActionBlockerSystem _blocker = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly MCXenoResinJellySystem _jelly = null!;
    [Dependency] private readonly SharedContainerSystem _containers = null!;
    [Dependency] private readonly SharedHandsSystem _hands = null!;

    internal EntityUid? FindJelly(EntityUid user)
    {
        if (!CanApplyJelly(user))
            return null;

        if (_hands.GetActiveItem(user) is { } held && TryComp<MCXenoResinJellyComponent>(held, out var jelly) &&
            _jelly.CanApply((held, jelly), user, user))
            return held;

        foreach (var item in _lookup.GetEntitiesInRange<MCXenoResinJellyComponent>(Transform(user).Coordinates,
                     UseRange, LookupFlags.Uncontained))
        {
            if (IsUsable(user, item))
                return item.Owner;
        }

        return null;
    }

    protected override bool OnCanExecute(Entity<MCAIAgentComponent> entity, MCAIActionUseJelly action)
    {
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

        if (!TryGetJelly(entity, action, out var item) || !_jelly.TryApply(item, entity, entity))
            return MCAIActionStatus.Failed;

        action.Started = true;
        return MCAIActionStatus.Running;
    }

    private bool TryGetJelly(Entity<MCAIAgentComponent> entity, MCAIActionUseJelly action,
        out Entity<MCXenoResinJellyComponent> item)
    {
        item = default;
        if (!CanApplyJelly(entity) || !entity.Comp.Memory.ContainerTryGet<EntityUid>(action.TargetKey, out var uid) ||
            !TryComp<MCXenoResinJellyComponent>(uid, out var jelly) || !IsUsable(entity, (uid, jelly)))
            return false;

        item = (uid, jelly);
        return true;
    }

    private bool CanApplyJelly(EntityUid user)
    {
        return !HasComp<MCXenoResinJellyFireproofComponent>(user) && _hands.GetActiveHand(user) is not null &&
            _blocker.CanInteract(user, user);
    }

    private bool IsUsable(EntityUid user, Entity<MCXenoResinJellyComponent> item)
    {
        return !TerminatingOrDeleted(item) && _jelly.CanApply(item, user, user) &&
            (_hands.GetActiveItem(user) == item.Owner ||
             !_containers.IsEntityOrParentInContainer(item) && Ai.InReach(user, item, UseRange));
    }
}
