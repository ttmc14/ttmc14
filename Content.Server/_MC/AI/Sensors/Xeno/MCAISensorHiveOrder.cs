using Content.Server._MC.Xeno.Hive.Planning;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Robust.Shared.Map;

namespace Content.Server._MC.AI.Sensors.Xeno;

public sealed partial class MCAISensorHiveOrder : MCAISensor<MCAISensorHiveOrder>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.2);

    [DataField(required: true)]
    public MCHiveOrder Order;

    [DataField(required: true)]
    public string DestinationKey = string.Empty;

    [DataField]
    public string? InRangeKey;

    [DataField]
    public string? WorkPositionKey;
}

public sealed class MCAISensorHiveOrderSystem : MCAISensorSystem<MCAISensorHiveOrder>
{
    [Dependency] private readonly MCHivePlanningSystem _hive = null!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorHiveOrder> args)
    {
        var sensor = args.Sensor;
        var memory = entity.Comp.Memory;
        if (!MCAISystem.AllowsWork(memory) || !_hive.TryGetOrder(entity, sensor.Order, out var member))
        {
            memory.ContainerRemove<EntityCoordinates>(sensor.DestinationKey);
            if (sensor.WorkPositionKey is { } missingWork)
            {
                memory.ContainerRemove<EntityCoordinates>(missingWork);
            }
            if (sensor.InRangeKey is { } missing)
            {
                memory.StateSet(missing, false);
            }

            return false;
        }

        memory.ContainerSet(sensor.DestinationKey, member.Destination);
        var work = member.WorkPosition ?? member.Destination;
        if (sensor.WorkPositionKey is { } workKey)
        {
            memory.ContainerSet(workKey, work);
        }
        if (sensor.InRangeKey is { } key)
        {
            memory.StateSet(key, Ai.IsOnWorkTile(entity, work));
        }

        return true;
    }
}
