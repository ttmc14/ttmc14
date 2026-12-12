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
/// Finds a tile for a minion to skirmish from or to catch opponents in its acid cloud.
/// </summary>
public sealed partial class MCAISensorXenoCombatPosition : MCAISensor<MCAISensorXenoCombatPosition>
{
    [DataField(required: true)]
    public string DestinationKey = string.Empty;

    [DataField]
    public bool Blast;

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
        if (contacts.Count == 0)
        {
            sensor.OnFilteredOut(memory);
            return false;
        }

        var originTile = _maps.TileIndicesFor(grid, gridComp, origin);
        var visited = new HashSet<Vector2i>();
        var fire = _fire.GetTiles(grid);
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
            var nearest = float.MaxValue;
            foreach (var contact in contacts)
            {
                nearest = Math.Min(nearest, Vector2.DistanceSquared(contact.Coordinates.Position, origin.Position));
            }

            if (nearest < 12.25f)
            {
                for (var x = -4; x <= 4; x++)
                {
                    for (var y = -4; y <= 4; y++)
                    {
                        Consider(originTile + new Vector2i(x, y));
                    }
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
            if (!visited.Add(tile) || fire?.Contains(tile) == true ||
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

            if (hit == 0 || !sensor.Blast && clearance < 12.25f)
                return;

            var distanceToSite = Vector2.Distance(origin.Position, site.Position);
            var score = hit * 20f - distanceToSite + (previous == site ? 1f : 0f);
            if (score <= bestScore)
                return;

            bestScore = score;
            best = site;
        }
    }
}
