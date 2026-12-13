using Content.Server._MC.Xeno.Hive.Planning;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._RMC14.Xenonids.Egg;

namespace Content.Server._MC.AI.Sensors.Xeno;

/// <summary>
/// Limits egg laying to safe weed patches without a nearby clutch.
/// </summary>
public sealed partial class MCAISensorXenoNest : MCAISensor<MCAISensorXenoNest>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(3);
}

public sealed class MCAISensorXenoNestSystem : MCAISensorSystem<MCAISensorXenoNest>
{
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly MCXenoShelterSystem _shelter = null!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorXenoNest> args)
    {
        var site = Transform(entity).Coordinates;
        return MCAISystem.AllowsWork(args.Memory) && _shelter.IsShelter(entity, site) &&
               _lookup.GetEntitiesInRange<XenoEggComponent>(site, 4f, LookupFlags.Uncontained).Count == 0;
    }
}
