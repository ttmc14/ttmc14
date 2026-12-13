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

    [DataField]
    public bool ReserveJelly;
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
        EntityCoordinates? exit = null;
        var transform = Transform(entity);
        if (transform.GridUid is { } grid &&
            TryComp<MapGridComponent>(grid, out var gridComp) && _fire.GetTiles(grid, entity) is { } fire)
        {
            var tile = _maps.TileIndicesFor(grid, gridComp, transform.Coordinates);
            onFireTile = _fire.IsStandingInFire(entity, fire, tile);
            nearFire = MCAIFireHazardSystem.IsNearFire(fire, tile, 1);
            if (nearFire)
            {
                var current = _transform.WithEntityId(transform.Coordinates, grid);
                _planning.ReportHazard(entity, current, TimeSpan.FromSeconds(3));
                exit = _shelter.FindFireExit(entity, current, onFireTile);
            }
        }

        memory.StateSet("FireExitAvailable", exit is not null);
        memory.StateSet(MCAIFacts.OnFireTile, onFireTile);
        memory.StateSet(MCAIFacts.NearFire, nearFire);
        if (exit is { } destination)
        {
            memory.ContainerSet("FireExitSite", destination);
        }
        else
        {
            memory.ContainerRemove<EntityCoordinates>("FireExitSite");
        }

        var needsJelly = burning || nearFire || memory.StateHas(MCAIFacts.Threatened);
        if (!onFireTile && (needsJelly || !sensor.ReserveJelly))
        {
            EntityUid? previous = memory.ContainerTryGet<EntityUid>(sensor.JellyTargetKey, out var uid) ? uid : null;
            if (_jelly.FindJelly(entity, previous: previous) is { } item)
            {
                if (previous != item)
                {
                    memory.ContainerSet(sensor.JellyTargetKey, item);
                }

                memory.StateSet(sensor.JellyUsableKey, true);
                return burning;
            }
        }

        memory.ContainerRemove<EntityUid>(sensor.JellyTargetKey);
        memory.StateSet(sensor.JellyUsableKey, false);

        return burning;
    }
}
