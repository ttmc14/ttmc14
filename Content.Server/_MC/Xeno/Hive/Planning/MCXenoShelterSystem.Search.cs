using System.Linq;
using System.Numerics;
using Content.Server._MC.AI;
using Content.Server._MC.AI.Sensors.Xeno;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._RMC14.Entrenching;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._MC.Xeno.Hive.Planning;

public sealed partial class MCXenoShelterSystem
{
    private const float RetreatClearance = 18f;
    private const float RecoveryClearance = 12f;
    private const int SearchTileLimit = 768;
    private const CollisionGroup CoverMask = CollisionGroup.Impassable | CollisionGroup.InteractImpassable;
    private static readonly Vector2i[] Neighbors = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];

    [Dependency] private readonly SharedMapSystem _maps = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly TurfSystem _turf = null!;
    [Dependency] private readonly MCAISystem _ai = null!;
    [Dependency] private readonly MCAIFireHazardSystem _fire = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hives = null!;
    [Dependency] private readonly MCHivePlanningSystem _planning = null!;

    internal bool IsSafeForMovement(EntityCoordinates site)
    {
        return TryComp<MapGridComponent>(site.EntityId, out var grid) &&
            !_fire.IsNearFire(site.EntityId, _maps.TileIndicesFor(site.EntityId, grid, site), 0);
    }

    internal EntityCoordinates? FindRecoverySite(EntityUid uid, EntityCoordinates current,
        IReadOnlyList<MCAIXenoContact> enemies, EntityCoordinates? danger, EntityCoordinates? previous)
    {
        return FindSite(uid, current, enemies, danger, previous, recovery: true);
    }

    internal EntityCoordinates? FindEscapeSite(EntityUid uid, EntityCoordinates current,
        IReadOnlyList<MCAIXenoContact> enemies, EntityCoordinates? danger, EntityCoordinates? previous)
    {
        return FindSite(uid, current, enemies, danger, previous, recovery: false);
    }

    internal EntityCoordinates? FindFireExit(EntityUid uid, EntityCoordinates current, bool onFireTile)
    {
        if (_fire.GetTiles(current.EntityId) is not { } fire ||
            !TryComp<MapGridComponent>(current.EntityId, out var grid))
            return null;

        var origin = _maps.TileIndicesFor(current.EntityId, grid, current);
        foreach (var (tile, site, _) in Walk(current, grid, fire, _ => 0f, onFireTile, 96))
        {
            if (tile != origin && !MCAIFireHazardSystem.IsNearFire(fire, tile, onFireTile ? 0 : 1) &&
                !_ai.RecentlyUnreachable(uid, site))
                return site;
        }

        return null;
    }

    private EntityCoordinates? FindSite(EntityUid uid, EntityCoordinates current,
        IReadOnlyList<MCAIXenoContact> enemies, EntityCoordinates? danger, EntityCoordinates? previous, bool recovery)
    {
        if (!TryComp<MapGridComponent>(current.EntityId, out var grid))
            return null;

        var gridUid = current.EntityId;
        var fire = _fire.IsProtected(uid) ? null : _fire.GetTiles(gridUid);
        var threatened = enemies.Count > 0 || danger is not null;
        var hive = _hives.GetHive(uid)?.Owner ?? uid;
        var center = _planning.GetBaseCenter(hive, gridUid);
        var originClearance = Clearance(current.Position);
        var best = recovery ? float.NegativeInfinity : Score(current, 0f);
        EntityCoordinates? result = null;
        foreach (var (tile, site, cost) in Walk(current, grid, fire, ApproachPenalty, false, SearchTileLimit))
        {
            if (_ai.RecentlyUnreachable(uid, site) || fire?.Contains(tile) == true)
                continue;

            if (recovery && (threatened && Clearance(site.Position) < RecoveryClearance || !IsShelter(uid, site)))
                continue;

            var score = Score(site, cost);
            if (fire is not null && MCAIFireHazardSystem.IsNearFire(fire, tile, 1))
            {
                score -= 3f;
            }

            if (score <= best)
                continue;

            best = score;
            result = site;

            if (recovery && !threatened && cost == 0f)
                break;
        }

        return result;

        float ApproachPenalty(Vector2 position)
        {
            return threatened ? Math.Max(0f, Math.Min(originClearance, RecoveryClearance) - Clearance(position)) : 0f;
        }

        float Clearance(Vector2 position)
        {
            var distance = danger is { } source
                ? Vector2.DistanceSquared(position, source.Position)
                : RetreatClearance * RetreatClearance;
            foreach (var enemy in enemies)
            {
                distance = Math.Min(distance, Vector2.DistanceSquared(position, enemy.Coordinates.Position));
            }

            return MathF.Sqrt(distance);
        }

        float Score(EntityCoordinates site, float cost)
        {
            var score = -cost * (threatened ? 0.16f : 1f);
            if (center is { } baseCenter)
            {
                score += 0.75f / (1f + Vector2.Distance(site.Position, baseCenter.Position));
            }

            if (previous == site)
            {
                score += 1.75f;
            }

            if (!threatened)
                return score;

            var clearance = Clearance(site.Position);
            score += clearance;
            if (clearance >= RecoveryClearance &&
                (danger is null || HasCover(danger.Value.Position, site)) &&
                enemies.All(enemy => HasCover(enemy.Coordinates.Position, site, enemy.Target)))
            {
                score += 0.75f;
            }

            return score;
        }
    }

    private IEnumerable<(Vector2i Index, EntityCoordinates Site, float Cost)> Walk(
        EntityCoordinates origin,
        MapGridComponent grid,
        IReadOnlySet<Vector2i>? fire,
        Func<Vector2, float> penalty,
        bool allowFireExit,
        int limit)
    {
        var gridUid = origin.EntityId;
        var start = _maps.TileIndicesFor(gridUid, grid, origin);
        var frontier = new PriorityQueue<Vector2i, float>();
        var costs = new Dictionary<Vector2i, float> { [start] = 0f };
        frontier.Enqueue(start, 0f);

        while (limit > 0 && frontier.TryDequeue(out var tile, out var cost))
        {
            if (cost > costs[tile])
                continue;

            limit--;
            yield return (tile, _maps.GridTileToLocal(gridUid, grid, tile), cost);
            foreach (var direction in Neighbors)
            {
                var next = tile + direction;
                var burning = fire?.Contains(next) == true;
                if (burning && (!allowFireExit || fire?.Contains(tile) != true) ||
                    !_maps.TryGetTileRef(gridUid, grid, next, out var cell) || cell.Tile.IsEmpty ||
                    _turf.IsTileBlocked(gridUid, next, MCAISystem.ApproachMask, grid))
                    continue;

                var position = _maps.GridTileToLocal(gridUid, grid, next).Position;
                var nextCost = cost + (burning ? 8f : 1f) + penalty(position);
                if (costs.TryGetValue(next, out var known) && known <= nextCost)
                    continue;

                costs[next] = nextCost;
                frontier.Enqueue(next, nextCost);
            }
        }
    }

    private bool HasCover(Vector2 threat, EntityCoordinates site, EntityUid? threatUid = null)
    {
        var from = _transform.ToMapCoordinates(new EntityCoordinates(site.EntityId, threat));
        var to = _transform.ToMapCoordinates(site);
        return !_interaction.InRangeUnobstructed(from, to, 0f, CoverMask,
            uid => uid == threatUid || HasComp<BarricadeComponent>(uid));
    }
}
