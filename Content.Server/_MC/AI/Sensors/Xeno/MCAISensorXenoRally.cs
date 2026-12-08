using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._RMC14.Xenonids;
using Content.Shared._RMC14.Xenonids.Construction;
using Robust.Shared.Map;

namespace Content.Server._MC.AI.Sensors.Xeno;

/// <summary>
/// Finds a nearby ally to regroup with while their reported enemy is still at a distance.
/// </summary>
public sealed partial class MCAISensorXenoRally : MCAISensor<MCAISensorXenoRally>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.55);

    [DataField(required: true)]
    public string DestinationKey = string.Empty;
}

public sealed class MCAISensorXenoRallySystem : MCAISensorSystem<MCAISensorXenoRally>
{
    [Dependency] private readonly MCAIXenoPerceptionSystem _perception = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorXenoRally> args)
    {
        var transform = Transform(entity);
        var memory = entity.Comp.Memory;
        var key = args.Sensor.DestinationKey;
        if (!memory.StateHas("Retreat") && !memory.StateHas("Recover") &&
            TryComp<XenoComponent>(entity, out var xeno) && xeno.Tier != 0 &&
            (!HasComp<XenoConstructionComponent>(entity) || memory.StateHas("Threatened")) &&
            transform.GridUid is { } grid)
        {
            var location = _transform.WithEntityId(transform.Coordinates, grid);
            if (_perception.GetSharedContact(entity, location) is { } sighting &&
                !location.InRange(EntityManager, Transform(sighting.Target).Coordinates, 4f))
            {
                var site = _transform.WithEntityId(Transform(sighting.Observer).Coordinates, grid);
                if (!location.InRange(EntityManager, site, 3f) && !Ai.RecentlyUnreachable(entity, site))
                {
                    memory.ContainerSet(key, site);
                    return true;
                }
            }
        }

        memory.ContainerRemove<EntityCoordinates>(key);
        return false;
    }
}
