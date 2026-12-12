using System.Numerics;
using Content.Server._MC.Xeno.Hive.Planning;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Engineering.Miners.Components;
using Content.Shared._RMC14.Entrenching;
using Content.Shared._RMC14.Power;
using Content.Shared._RMC14.TacticalMap;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;

namespace Content.Server._MC.AI.Sensors.Xeno;

public sealed partial class MCAISensorXenoDemolition : MCAISensor<MCAISensorXenoDemolition>
{
    [DataField]
    public bool Construction;

    [DataField(required: true)]
    public string TargetKey = string.Empty;

    [DataField(required: true)]
    public string ApproachKey = string.Empty;

    [DataField]
    public string? BarricadeKey;

    /// <inheritdoc/>
    public override void OnFilteredOut(MCAIMemory memory)
    {
        base.OnFilteredOut(memory);
        memory.ContainerRemove<EntityUid>(TargetKey);
        memory.ContainerRemove<EntityCoordinates>(ApproachKey);
        if (BarricadeKey is { } key)
        {
            memory.StateSet(key, false);
        }
    }

    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.8);
}

public sealed class MCAISensorXenoDemolitionSystem : MCAISensorSystem<MCAISensorXenoDemolition>
{
    [Dependency] private readonly MCAIDemolitionSystem _demolition = null!;
    [Dependency] private readonly MCHivePlanningSystem _hive = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly SharedContainerSystem _containers = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly SharedRMCPowerSystem _power = null!;
    [Dependency] private readonly SharedDoorSystem _doors = null!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorXenoDemolition> args)
    {
        var sensor = args.Sensor;
        var memory = entity.Comp.Memory;
        if (!TryComp<XenoComponent>(entity, out var xeno) || xeno.Tier == 0 ||
            memory.StateHas(MCAIFacts.Enemy) || memory.StateHas(MCAIFacts.GrenadeDanger) ||
            !MCAISystem.AllowsWork(memory) ||
            Transform(entity).GridUid is not { } grid)
        {
            sensor.OnFilteredOut(memory);

            return false;
        }

        var start = _transform.WithEntityId(Transform(entity).Coordinates, grid);
        memory.ContainerTryGet<EntityUid>(sensor.TargetKey, out var previous);
        EntityUid? bestTarget = null;
        var bestSite = EntityCoordinates.Invalid;
        var bestScore = float.MaxValue;

        if (sensor.Construction)
        {
            foreach (var target in _hive.GetConstructionObstructions(entity))
            {
                if (_demolition.CanClearConstruction(entity, target))
                    Consider(target, 0);
            }
        }
        else
        {
            foreach (var target in _lookup.GetEntitiesInRange(start, 8f, LookupFlags.Uncontained))
            {
                if (_demolition.IsProtected(target))
                    continue;

                if (GetLocalBias(target) is { } bias)
                    Consider(target, bias);
            }

            // Stopping active production takes precedence over local demolition.
            var localTarget = bestTarget;
            var localSite = bestSite;
            var localScore = bestScore;
            bestTarget = null;
            bestScore = float.MaxValue;
            var objectives = _hive.GetObjectives(grid);
            if (_hive.GetAssignedMiner(entity, grid) is { } miner)
            {
                Consider(miner, 0);
                if (bestTarget is null)
                {
                    Ai.DeferTarget(entity, sensor.TargetKey, miner);
                    _hive.ReleaseMiner(entity, grid, miner);
                }
            }

            if (bestTarget is null)
            {
                bestTarget = localTarget;
                bestSite = localSite;
                bestScore = localScore;
            }
            else
            {
                bestScore = float.MinValue;
            }

            foreach (var reactor in objectives.Reactors)
            {
                if (TryComp<RMCFusionReactorComponent>(reactor, out var comp) &&
                    _power.CanSabotageReactor((reactor, comp)) &&
                    (reactor == previous || HasComp<XenoMapTrackedComponent>(reactor) ||
                     _power.IsReactorRepaired((reactor, comp))))
                    Consider(reactor, 2);
            }

            foreach (var objective in objectives.ReconTargets)
            {
                Consider(objective, 14);
            }
        }

        if (!sensor.Construction && bestTarget != previous && HasComp<MCMinerComponent>(previous))
        {
            _hive.ReleaseMiner(entity, grid, previous);
        }

        if (sensor.BarricadeKey is { } barricadeKey)
            memory.StateSet(barricadeKey, HasComp<BarricadeComponent>(bestTarget));

        if (bestTarget is not { } selected)
        {
            memory.ContainerRemove<EntityUid>(sensor.TargetKey);
            memory.ContainerRemove<EntityCoordinates>(sensor.ApproachKey);
            return false;
        }

        memory.ContainerSet(sensor.TargetKey, selected);
        memory.ContainerSet(sensor.ApproachKey, bestSite);
        return true;

        void Consider(EntityUid target, float bias)
        {
            if (TerminatingOrDeleted(target) || Transform(target).GridUid != grid ||
                _containers.IsEntityInContainer(target) && !HasComp<MCAIReconTargetComponent>(target) ||
                Ai.RecentlyUnreachable(entity, target))
                return;

            var targetPosition = _transform.WithEntityId(Transform(target).Coordinates, grid).Position;
            var score = Vector2.Distance(start.Position, targetPosition) + bias - (target == previous ? 2f : 0f);
            if (score >= bestScore || !_demolition.TryFindApproach(entity, target,
                    site => Ai.RecentlyUnreachable(entity, site), out var approach))
                return;

            bestScore = score;
            bestTarget = target;
            bestSite = approach;
        }

        float? GetLocalBias(EntityUid target)
        {
            if (HasComp<BarricadeComponent>(target) && _demolition.CanClearConstruction(entity, target))
                return -5f;

            var blockedDoor = TryComp<DoorComponent>(target, out var door) &&
                door.State is DoorState.Closed or DoorState.Denying or DoorState.Welded &&
                !_doors.CanOpen(target, door, entity);
            if ((blockedDoor || HasComp<MCAIWindowComponent>(target)) &&
                _demolition.CanClearConstruction(entity, target))
                return 4f;

            if (TryComp<RMCApcComponent>(target, out var apc) && _power.CanBreakApc((target, apc)))
                return 2f;

            return _demolition.CanBreakLight(target) ? 3f : null;
        }
    }
}
