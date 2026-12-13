using System.Numerics;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._MC.AI.Sensors.Xeno;

/// <summary>
/// Finds a tile to keep enemies at range or catch them in an acid cloud.
/// </summary>
public sealed partial class MCAISensorXenoCombatPosition : MCAISensor<MCAISensorXenoCombatPosition>
{
    [DataField(required: true)]
    public string DestinationKey = string.Empty;

    [DataField]
    public bool Blast;

    [DataField]
    public float MinimumDistance = 3.5f;

    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.24);

    /// <inheritdoc/>
    public override void OnFilteredOut(MCAIMemory memory)
    {
        base.OnFilteredOut(memory);
        memory.ContainerRemove<EntityCoordinates>(DestinationKey);
        if (Blast)
        {
            memory.StateSet("AtBlastSite", false);
        }
    }
}

public sealed class MCAISensorXenoCombatPositionSystem : MCAISensorSystem<MCAISensorXenoCombatPosition>
{
    [Dependency] private readonly MCAIXenoPerceptionSystem _perception = null!;
    [Dependency] private readonly SharedMapSystem _maps = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly TurfSystem _turf = null!;
    [Dependency] private readonly MCAIFireHazardSystem _fire = null!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorXenoCombatPosition> args)
    {
        var sensor = args.Sensor;
        var memory = args.Memory;
        if (!TryComp<MCAIXenoPerceptionComponent>(entity, out var perception) ||
            Transform(entity).GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var gridComp))
        {
            sensor.OnFilteredOut(memory);
            return false;
        }

        var origin = _transform.WithEntityId(Transform(entity).Coordinates, grid);
        var contacts = _perception.Observe((entity.Owner, perception), origin);
        var nearest = float.MaxValue;
        if (!sensor.Blast)
        {
            for (var i = 0; i < contacts.Count; i++)
            {
                nearest = Math.Min(nearest, Vector2.DistanceSquared(contacts[i].Coordinates.Position, origin.Position));
            }
        }

        var minimum = sensor.MinimumDistance * sensor.MinimumDistance;
        if (contacts.Count == 0 || !sensor.Blast && nearest >= minimum)
        {
            sensor.OnFilteredOut(memory);
            return false;
        }

        var originTile = _maps.TileIndicesFor(grid, gridComp, origin);
        HashSet<Vector2i>? visited = sensor.Blast ? [] : null;
        var fire = _fire.GetTiles(grid, entity);
        memory.ContainerTryGet<EntityCoordinates>(sensor.DestinationKey, out var previous);
        EntityCoordinates? best = null;
        var bestScore = float.NegativeInfinity;
        if (sensor.Blast)
        {
            Consider(originTile);
            foreach (var contact in contacts)
            {
                var tile = _maps.TileIndicesFor(grid, gridComp, contact.Coordinates);
                for (var x = -2; x <= 2; x++)
                {
                    for (var y = -2; y <= 2; y++)
                    {
                        Consider(tile + new Vector2i(x, y));
                    }
                }
            }

            memory.StateSet("AtBlastSite", best is { } blastSite && Ai.IsOnWorkTile(entity, blastSite));
        }
        else
        {
            for (var x = -4; x <= 4; x++)
            {
                for (var y = -4; y <= 4; y++)
                {
                    Consider(originTile + new Vector2i(x, y));
                }
            }
        }

        if (best is not { } selected)
        {
            sensor.OnFilteredOut(memory);
            return false;
        }

        memory.ContainerSet(sensor.DestinationKey, selected);
        return true;

        void Consider(Vector2i tile)
        {
            if (visited?.Add(tile) == false || fire?.Contains(tile) == true ||
                !_maps.TryGetTileRef(grid, gridComp, tile, out var cell) || cell.Tile.IsEmpty ||
                _turf.IsTileBlocked(grid, tile, MCAISystem.ApproachMask, gridComp))
                return;

            var site = _maps.GridTileToLocal(grid, gridComp, tile);
            if (Ai.RecentlyUnreachable(entity, site) || !Ai.InReach(entity, site, 0f))
                return;

            var hit = 0;
            var clearance = float.MaxValue;
            var from = _transform.ToMapCoordinates(site);
            foreach (var contact in contacts)
            {
                var distance = Vector2.DistanceSquared(site.Position, contact.Coordinates.Position);
                clearance = Math.Min(clearance, distance);
                if (distance <= (sensor.Blast ? 6.25f : 49f) &&
                    _interaction.InRangeUnobstructed(from, _transform.ToMapCoordinates(contact.Coordinates), 0f,
                        MCAISystem.ApproachMask, uid => uid == contact.Target))
                {
                    hit++;
                }
            }

            if (hit == 0 || !sensor.Blast && clearance <= nearest)
                return;

            var distanceToSite = Vector2.Distance(origin.Position, site.Position);
            var score = hit * 20f - distanceToSite + (previous == site ? 1f : 0f);
            // Gain distance in stages when there is no firing position within one search.
            if (!sensor.Blast && clearance < minimum)
            {
                score = clearance - minimum - distanceToSite;
            }

            if (score <= bestScore)
                return;

            bestScore = score;
            best = site;
        }
    }
}
