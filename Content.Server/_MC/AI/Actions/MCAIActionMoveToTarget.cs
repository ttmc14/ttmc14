using Content.Server.NPC.Components;
using Content.Server.NPC.Pathfinding;
using Content.Server.NPC.Systems;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._RMC14.Xenonids;
using Robust.Shared.Map;

namespace Content.Server._MC.AI.Actions;

public sealed partial class MCAIActionMoveToTarget : MCAIAction<MCAIActionMoveToTarget>
{
    [DataField]
    public string TargetKey = string.Empty;

    [DataField]
    public float Range = 1.15f;

    [DataField]
    public bool ArriveOnTile;

    [DataField]
    public bool BreakBarricades;

    [DataField]
    public bool HoldPosition;

    [DataField]
    public string? DeferredTargetKey;

    [DataField]
    public bool AvoidBreaching;

    [DataField]
    public string? SpitTargetKey;
}

public sealed partial class MCAIActionMoveToTargetSystem : MCAIActionSystem<MCAIActionMoveToTarget>
{
    [Dependency] private readonly NPCSteeringSystem _steering = null!;
    [Dependency] private readonly MCAIActionSpitSystem _spit = null!;

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity,
        MCAIActionMoveToTarget action, float frameTime)
    {
        if (!GetCoordinates(entity.Comp.Memory, action.TargetKey, out var destination))
            return MCAIActionStatus.Failed;

        if (action.ArriveOnTile && Ai.IsOnWorkTile(entity, destination))
            return MCAIActionStatus.Finished;

        if (action.HoldPosition && Ai.InReach(entity, destination, action.Range))
        {
            _steering.Unregister(entity);
            return MCAIActionStatus.Running;
        }

        if (action.SpitTargetKey is { } spitTarget)
        {
            _spit.TrySpit(entity, spitTarget, 7f);
        }

        var steering = _steering.Register(entity, destination);
        steering.Range = action.ArriveOnTile ? 0f : action.Range;
        steering.StayOnGrid = true;
        steering.ArrivalMask = MCAISystem.ApproachMask;
        steering.Flags = PathFlags.Interact | (action.BreakBarricades ? PathFlags.BreakBarricades : PathFlags.None);
        if (TryComp<XenoComponent>(entity, out var xeno))
        {
            steering.Flags |= PathFlags.OpenResinDoors | PathFlags.AvoidFire;
            if (!action.AvoidBreaching && (xeno.Tier > 0 || action.BreakBarricades))
            {
                steering.Flags |= PathFlags.BreakBarricades | PathFlags.BreakDoors | PathFlags.BreakWindows;
            }
        }

        if (steering.Status == SteeringStatus.NoPath &&
            entity.Comp.Memory.ContainerTryGet<EntityUid>(action.DeferredTargetKey ?? action.TargetKey, out var target))
        {
            Ai.DeferTarget(entity, action.DeferredTargetKey ?? action.TargetKey, target);
        }

        if (steering.Status == SteeringStatus.NoPath)
        {
            if (destination.EntityId == Transform(entity).GridUid)
                Ai.DeferDestination(entity, destination);

            var ev = new MCAIDestinationFailedEvent(destination);
            RaiseLocalEvent(entity, ref ev);
        }

        return steering.Status switch
        {
            SteeringStatus.InRange => MCAIActionStatus.Finished,
            SteeringStatus.NoPath => MCAIActionStatus.Failed,
            _ => MCAIActionStatus.Running,
        };
    }

    protected override void OnActionShutdown(Entity<MCAIAgentComponent> ent,
        ref MCAIActionShutdownEvent<MCAIActionMoveToTarget> args)
    {
        _steering.Unregister(ent);
    }

    private bool GetCoordinates(MCAIMemory memory, string targetKey, out EntityCoordinates coordinates)
    {
        coordinates = EntityCoordinates.Invalid;

        if (memory.ContainerTryGet<EntityUid>(targetKey, out var targetUid))
        {
            coordinates = new EntityCoordinates(targetUid, 0, 0);
            return true;
        }

        if (memory.ContainerTryGet<EntityCoordinates>(targetKey, out var entityCoordinates))
        {
            coordinates = entityCoordinates;
            return true;
        }

        return false;
    }
}
