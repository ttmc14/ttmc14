using Content.Server._MC.AI.Actions;
using Content.Server._MC.Xeno.Hive.Planning;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._RMC14.Atmos;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._MC.AI.Sensors.Xeno;

public sealed partial class MCAISensorXenoFire : MCAISensor<MCAISensorXenoFire>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.2);

    [DataField(required: true)]
    public string JellyTargetKey = string.Empty;

    [DataField(required: true)]
    public string JellyUsableKey = string.Empty;
}

public sealed class MCAISensorXenoFireSystem : MCAISensorSystem<MCAISensorXenoFire>
{
    [Dependency] private readonly MCAIActionUseJellySystem _jelly = null!;
    [Dependency] private readonly SharedRMCFlammableSystem _flammable = null!;
    [Dependency] private readonly MCAIFireHazardSystem _fire = null!;
    [Dependency] private readonly MCXenoShelterSystem _shelter = null!;
    [Dependency] private readonly MCHivePlanningSystem _planning = null!;
    [Dependency] private readonly SharedMapSystem _maps = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorXenoFire> args)
    {
        var memory = args.Memory;
        var sensor = args.Sensor;
        var burning = _flammable.IsOnFire(entity.Owner);
        var onFireTile = false;
        var nearFire = false;
        var transform = Transform(entity);
        if (!_fire.IsProtected(entity) && transform.GridUid is { } grid &&
            TryComp<MapGridComponent>(grid, out var gridComp) && _fire.GetTiles(grid) is { } fire)
        {
            var tile = _maps.TileIndicesFor(grid, gridComp, transform.Coordinates);
            onFireTile = fire.Contains(tile);
            nearFire = MCAIFireHazardSystem.IsNearFire(fire, tile, 1);
            if (nearFire)
            {
                var current = _transform.WithEntityId(transform.Coordinates, grid);
                _planning.ReportHazard(entity, current, TimeSpan.FromSeconds(3));
                if (_shelter.FindFireExit(entity, current, onFireTile) is { } exit)
                {
                    memory.ContainerSet("FireExitSite", exit);
                }
                else
                {
                    memory.ContainerRemove<EntityCoordinates>("FireExitSite");
                }
            }
        }

        var wasNearFire = memory.StateHas(MCAIFacts.NearFire);
        memory.StateSet(MCAIFacts.OnFireTile, onFireTile);
        memory.StateSet(MCAIFacts.NearFire, nearFire);
        if (!nearFire && wasNearFire)
        {
            memory.ContainerRemove<EntityCoordinates>("FireExitSite");
        }

        if (_jelly.FindJelly(entity) is { } item)
        {
            memory.ContainerSet(sensor.JellyTargetKey, item);
            memory.StateSet(sensor.JellyUsableKey, true);
        }
        else
        {
            memory.ContainerRemove<EntityUid>(sensor.JellyTargetKey);
            memory.StateSet(sensor.JellyUsableKey, false);
        }

        return burning;
    }
}
