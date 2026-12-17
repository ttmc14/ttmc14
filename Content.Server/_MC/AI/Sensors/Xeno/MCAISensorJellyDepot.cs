using Content.Server._MC.AI.Actions;
using Content.Server._MC.Xeno.Hive.Planning;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Robust.Shared.Map;

namespace Content.Server._MC.AI.Sensors.Xeno;

public sealed partial class MCAISensorJellyDepot : MCAISensor<MCAISensorJellyDepot>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.5);

    [DataField(required: true)]
    public string DestinationKey = string.Empty;

    [DataField(required: true)]
    public string InRangeKey = string.Empty;
}

public sealed class MCAISensorJellyDepotSystem : MCAISensorSystem<MCAISensorJellyDepot>
{
    [Dependency] private readonly MCHivePlanningSystem _hive = null!;
    [Dependency] private readonly MCAIActionStockJellySystem _jelly = null!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorJellyDepot> args)
    {
        var sensor = args.Sensor;
        var memory = args.Memory;
        var ready = MCAISystem.AllowsWork(memory) && _jelly.CanStock(entity);
        if (ready && _hive.GetJellyDepot(entity) is { } site && !Ai.RecentlyUnreachable(entity, site))
        {
            memory.ContainerSet(sensor.DestinationKey, site);
            memory.StateSet(sensor.InRangeKey, Ai.IsOnWorkTile(entity, site));
        }
        else
        {
            memory.ContainerRemove<EntityCoordinates>(sensor.DestinationKey);
            memory.StateSet(sensor.InRangeKey, ready);
        }

        return ready;
    }
}
