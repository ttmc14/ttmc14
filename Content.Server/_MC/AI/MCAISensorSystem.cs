using System.Numerics;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Robust.Server.GameObjects;

namespace Content.Server._MC.AI;

public abstract class MCAISensorSystem<T> : EntitySystem where T : MCAISensor<T>
{
    [Dependency] protected readonly MCAISystem Ai = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCAIAgentComponent, MCAISensorUpdate<T>>(HandleSensorUpdate);
    }

    private void HandleSensorUpdate(Entity<MCAIAgentComponent> entity, ref MCAISensorUpdate<T> args)
    {
        var state = OnSensorUpdate(entity, ref args);
        if (state is null)
            return;

        args.Memory.StateSet(args.Sensor.ConditionKey, state.Value);
    }

    protected virtual bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity, ref MCAISensorUpdate<T> args)
    {
        return null;
    }
}

public abstract class MCAISensorHasComponentSystem<T, TComp> : MCAISensorSystem<T>
    where T : MCAISensor<T>
    where TComp : IComponent
{
    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<T> args)
    {
        return HasComp<TComp>(entity);
    }
}


public abstract partial class MCAISensorNearestWithComponentSystem<T, TComp> : MCAISensorSystem<T>
    where T : MCAISensorNearestComponent<T>
    where TComp : IComponent
{
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly TransformSystem _transform = null!;

    protected virtual bool ShouldSearch(T sensor) => true;

    protected virtual bool IsCandidate(EntityUid agent, EntityUid candidate, T sensor) => true;

    protected virtual float GetPriority(EntityUid candidate, T sensor) => 0f;

    protected sealed override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity, ref MCAISensorUpdate<T> args)
    {
        if (!ShouldSearch(args.Sensor))
        {
            args.Memory.ContainerRemove<EntityUid>(args.Sensor.OutputTargetKey);
            return false;
        }

        EntityUid? closestTarget = null;
        var closestDistance = float.MaxValue;
        var bestPriority = float.MinValue;

        var position = _transform.GetWorldPosition(entity);
        foreach (var inRangeEntity in _lookup.GetEntitiesInRange<TComp>(Transform(entity).Coordinates,
                     args.Sensor.VisionRadius, LookupFlags.Uncontained))
        {
            if (Ai.RecentlyUnreachable(entity, inRangeEntity.Owner))
                continue;

            if (entity.Owner == inRangeEntity.Owner || !IsCandidate(entity, inRangeEntity, args.Sensor))
                continue;

            var targetWorldPos = _transform.GetWorldPosition(inRangeEntity);
            var distance = Vector2.DistanceSquared(position, targetWorldPos);
            var priority = GetPriority(inRangeEntity, args.Sensor);

            if (priority < bestPriority || priority == bestPriority && distance >= closestDistance)
                continue;

            bestPriority = priority;
            closestDistance = distance;
            closestTarget = inRangeEntity;
        }

        if (closestTarget is null)
        {
            entity.Comp.Memory.ContainerRemove<EntityUid>(args.Sensor.OutputTargetKey);
            return false;
        }

        entity.Comp.Memory.ContainerSet(args.Sensor.OutputTargetKey, closestTarget.Value);
        return true;
    }
}
