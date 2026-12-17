using System.Numerics;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._RMC14.Atmos;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._MC.AI.Sensors.Xeno;

/// <summary>
/// Selects a burning hive member or a nearby burning tile within reach of acid spray.
/// </summary>
public sealed partial class MCAISensorXenoFireSupport : MCAISensor<MCAISensorXenoFireSupport>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.3);

    [DataField(required: true)]
    public string TargetKey = string.Empty;
}

public sealed class MCAISensorXenoFireSupportSystem : MCAISensorSystem<MCAISensorXenoFireSupport>
{
    [Dependency] private readonly SharedRMCFlammableSystem _flammable = null!;
    [Dependency] private readonly MCAIFireHazardSystem _fire = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hives = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly SharedMapSystem _maps = null!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorXenoFireSupport> args)
    {
        var key = args.Sensor.TargetKey;
        var transform = Transform(entity);
        args.Memory.ContainerRemove<EntityCoordinates>(key);
        if (transform.GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var floor))
            return false;

        var start = _transform.WithEntityId(transform.Coordinates, grid);
        if (Count<OnFireComponent>() > 0)
        {
            foreach (var ally in _lookup.GetEntitiesInRange<OnFireComponent>(start, 5f, LookupFlags.Uncontained))
            {
                if (ally.Owner == entity.Owner || !HasComp<XenoComponent>(ally) || !_mobs.IsAlive(ally.Owner) ||
                    !_flammable.IsOnFire(ally.Owner) || !_hives.FromSameHive(entity.Owner, ally.Owner) ||
                    !Ai.InReach(entity, ally.Owner, 5f))
                    continue;

                args.Memory.ContainerSet(key, _transform.WithEntityId(Transform(ally).Coordinates, grid));
                return true;
            }
        }

        if (_fire.GetTiles(grid, entity) is not { } tiles)
            return false;

        var origin = _maps.TileIndicesFor(grid, floor, start);
        var best = 10f;
        EntityCoordinates? destination = null;
        for (var x = -3; x <= 3; x++)
        {
            for (var y = -3; y <= 3; y++)
            {
                var index = origin + new Vector2i(x, y);
                if (index == origin || !tiles.Contains(index))
                    continue;

                var site = _maps.GridTileToLocal(grid, floor, index);
                var distance = Vector2.DistanceSquared(site.Position, start.Position);
                if (distance >= best || !Ai.InReach(entity, site, 3f))
                    continue;

                best = distance;
                destination = site;
            }
        }

        if (destination is not { } target)
            return false;

        args.Memory.ContainerSet(key, target);
        return true;
    }
}
