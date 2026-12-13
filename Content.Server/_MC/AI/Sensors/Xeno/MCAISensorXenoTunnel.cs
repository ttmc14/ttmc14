using Content.Server._MC.Xeno.Hive.Planning;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._RMC14.Xenonids.Construction.Tunnel;
using Content.Shared._RMC14.Xenonids.Weeds;
using Robust.Shared.Map.Components;

namespace Content.Server._MC.AI.Sensors.Xeno;

/// <summary>
/// Allows a new tunnel at an established weed front without sacrificing a weed source.
/// </summary>
public sealed partial class MCAISensorXenoTunnel : MCAISensor<MCAISensorXenoTunnel>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(5);
}

public sealed class MCAISensorXenoTunnelSystem : MCAISensorSystem<MCAISensorXenoTunnel>
{
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly SharedXenoWeedsSystem _weeds = null!;
    [Dependency] private readonly MCXenoShelterSystem _shelter = null!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorXenoTunnel> args)
    {
        var transform = Transform(entity);
        var site = transform.Coordinates;
        return MCAISystem.AllowsWork(args.Memory) && transform.GridUid is { } grid &&
               TryComp<MapGridComponent>(grid, out var floor) && _shelter.IsShelter(entity, site) &&
               !_weeds.IsOnWeeds((grid, floor), site, sourceOnly: true) &&
               _lookup.GetEntitiesInRange<XenoTunnelComponent>(site, 12f, LookupFlags.Uncontained).Count == 0;
    }
}
