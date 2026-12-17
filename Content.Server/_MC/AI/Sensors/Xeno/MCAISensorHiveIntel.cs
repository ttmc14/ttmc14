using Content.Server._MC.Xeno.Hive.Planning;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Robust.Shared.Map;

namespace Content.Server._MC.AI.Sensors.Xeno;

/// <summary>
/// Supplies an assignment to investigate a recent enemy group reported by a hivemate.
/// </summary>
public sealed partial class MCAISensorHiveIntel : MCAISensor<MCAISensorHiveIntel>
{
    [DataField(required: true)]
    public string TargetKey = string.Empty;

    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(1);

    /// <inheritdoc/>
    public override void OnFilteredOut(MCAIMemory memory)
    {
        base.OnFilteredOut(memory);
        memory.ContainerRemove<EntityCoordinates>(TargetKey);
    }
}

public sealed class MCAISensorHiveIntelSystem : MCAISensorSystem<MCAISensorHiveIntel>
{
    [Dependency] private readonly MCHivePlanningSystem _planning = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorHiveIntel> args)
    {
        var transform = Transform(entity);
        if (transform.GridUid is { } grid &&
            _planning.GetIntelAssignment(entity, _transform.WithEntityId(transform.Coordinates, grid)) is { } site)
        {
            args.Memory.ContainerSet(args.Sensor.TargetKey, site);
            return true;
        }

        args.Memory.ContainerRemove<EntityCoordinates>(args.Sensor.TargetKey);
        return false;
    }
}
