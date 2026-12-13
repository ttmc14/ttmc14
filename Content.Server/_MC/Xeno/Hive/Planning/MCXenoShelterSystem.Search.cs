using System.Linq;
using System.Numerics;
using Content.Server._MC.AI;
using Content.Server._MC.AI.Sensors.Xeno;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._RMC14.Entrenching;
using Content.Shared._RMC14.Xenonids.Construction.ResinWhisper;
using Content.Shared._RMC14.Xenonids.Weeds;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._MC.Xeno.Hive.Planning;

public sealed partial class MCXenoShelterSystem
{
    private const float RetreatClearance = 18f;
    private const float RecoveryClearance = 11f;
    private const int SearchTileLimit = 768;
    private const CollisionGroup CoverMask = CollisionGroup.Impassable | CollisionGroup.InteractImpassable;
    private static readonly Vector2i[] Neighbors = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];

    [Dependency] private readonly SharedMapSystem _maps = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly TurfSystem _turf = null!;
    [Dependency] private readonly SharedDoorSystem _doors = null!;
    [Dependency] private readonly MCAISystem _ai = null!;
    [Dependency] private readonly MCAIFireHazardSystem _fire = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hives = null!;
    [Dependency] private readonly MCHivePlanningSystem _planning = null!;

    internal bool IsSafeForMovement(EntityUid uid, EntityCoordinates site)
    {
        return TryComp<MapGridComponent>(site.EntityId, out var grid) &&
            !_fire.IsNearFire(uid, site.EntityId, _maps.TileIndicesFor(site.EntityId, grid, site), 0);
    }

    internal EntityCoordinates? FindFireExit(EntityUid uid, EntityCoordinates current, bool onFireTile)
    {
        if (_fire.GetTiles(current.EntityId, uid) is not { } fire ||
            !TryComp<MapGridComponent>(current.EntityId, out var grid))
            return null;

        var origin = _maps.TileIndicesFor(current.EntityId, grid, current);
        foreach (var (tile, site, _) in Walk(uid, current, grid, fire, _ => 0f, onFireTile, 96))
        {
            if (tile != origin && !MCAIFireHazardSystem.IsNearFire(fire, tile, onFireTile ? 0 : 1) &&
                !_ai.RecentlyUnreachable(uid, site))
                return site;
        }

        return null;
    }

    internal bool IsSafeRecoverySite(EntityUid uid, EntityCoordinates site,
        IReadOnlyList<MCAIXenoContact> enemies, EntityCoordinates? danger)
    {
        return IsShelter(uid, site) && IsSafeForMovement(uid, site) &&
               GetClearance(site.Position, enemies, danger) >= RecoveryClearance;
    }

    internal EntityCoordinates? FindSite(EntityUid uid, EntityCoordinates current,
        IReadOnlyList<MCAIXenoContact> enemies, EntityCoordinates? danger, EntityCoordinates? previous, bool retreat)
    {
        if ((!retreat && Count<XenoWeedsComponent>() == 0) ||
            !TryComp<MapGridComponent>(current.EntityId, out var grid))
            return null;

        var gridUid = current.EntityId;
        var fire = _fire.GetTiles(gridUid, uid);
        var threatened = enemies.Count > 0 || danger is not null;
        var hive = _hives.GetHive(uid)?.Owner ?? uid;
        var center = _planning.GetBaseCenter(hive, gridUid);
        var originClearance = Clearance(current.Position);
        var best = float.NegativeInfinity;
        var bestEscape = retreat ? Score(current, 0f) : float.PositiveInfinity;
        EntityCoordinates? escape = null;
        EntityCoordinates? result = null;
        foreach (var (tile, site, cost) in Walk(uid, current, grid, fire, ApproachPenalty, false, SearchTileLimit))
        {
            if (_ai.RecentlyUnreachable(uid, site) || fire?.Contains(tile) == true)
                continue;

            var sheltered = (!threatened || Clearance(site.Position) >= RecoveryClearance) && IsShelter(uid, site);
            if (!retreat && !sheltered)
                continue;

            if (!retreat && cost == 0f)
                return site;

            var score = Score(site, cost);
            if (fire is not null && MCAIFireHazardSystem.IsNearFire(fire, tile, 1))
            {
                score -= 3f;
            }

            if (score > bestEscape)
            {
                bestEscape = score;
                escape = site;
            }

            if (!sheltered || score <= best)
                continue;

            best = score;
            result = site;
        }

        if (escape is { } clear && (result is null ||
            Vector2.DistanceSquared(clear.Position, result.Value.Position) > 9f))
            return clear;

        return result;

        float ApproachPenalty(Vector2 position)
        {
            return threatened ? Math.Max(0f, Math.Min(originClearance, RecoveryClearance) - Clearance(position)) : 0f;
        }

        float Clearance(Vector2 position) => GetClearance(position, enemies, danger);

        float Score(EntityCoordinates site, float cost)
        {
            var score = -cost * (retreat && threatened ? 0.16f : 1f);
            if (center is { } baseCenter)
            {
                score += 0.75f / (1f + Vector2.Distance(site.Position, baseCenter.Position));
            }

            if (previous == site)
            {
                score += 1.75f;
            }

            if (!retreat || !threatened)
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

    private static float GetClearance(Vector2 position, IReadOnlyList<MCAIXenoContact> enemies,
        EntityCoordinates? danger)
    {
        var distance = danger is { } source
            ? Vector2.DistanceSquared(position, source.Position)
            : RetreatClearance * RetreatClearance;
        for (var i = 0; i < enemies.Count; i++)
        {
            distance = Math.Min(distance, Vector2.DistanceSquared(position, enemies[i].Coordinates.Position));
        }

        return MathF.Sqrt(distance);
    }

    private IEnumerable<(Vector2i Index, EntityCoordinates Site, float Cost)> Walk(
        EntityUid uid,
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
        Func<EntityUid, bool> ignore = CanOpenResinDoor;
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
                    _turf.IsTileBlocked(gridUid, next, MCAISystem.ApproachMask, grid, ignore: ignore))
                    continue;

                var position = _maps.GridTileToLocal(gridUid, grid, next).Position;
                var nextCost = cost + (burning ? 8f : 1f) + penalty(position);
                if (costs.TryGetValue(next, out var known) && known <= nextCost)
                    continue;

                costs[next] = nextCost;
                frontier.Enqueue(next, nextCost);
            }
        }

        bool CanOpenResinDoor(EntityUid obstacle)
        {
            return HasComp<ResinDoorComponent>(obstacle) && TryComp<DoorComponent>(obstacle, out var door) &&
                   (door.BumpOpen || door.ClickOpen) && _doors.CanOpen(obstacle, door, user: uid);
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
