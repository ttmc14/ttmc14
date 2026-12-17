using Content.Shared._RMC14.Entrenching;
using Content.Shared._RMC14.Marines;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.Doors.Components;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Shared._MC.Xeno.Abilities.General.AcidSpray;

public sealed partial class MCXenoAcidSpraySystem
{
    /// <summary>
    /// Fills a caller-owned buffer with the tiles a spray would cover in traversal order.
    /// </summary>
    public void CollectPreviewTiles(
        Entity<MCXenoAcidSprayComponent> entity,
        EntityCoordinates target,
        List<TileRef> tiles)
    {
        tiles.Clear();
        if (!TryGetRoute(entity, target, out var gridId, out var start, out var end) ||
            !TryComp<MapGridComponent>(gridId, out var grid))
        {
            return;
        }

        var route = new SprayRoute(start, end, entity.Comp.MaxTiles);
        var previous = start;
        var hasNext = route.MoveNext(out var next);
        while (hasNext)
        {
            hasNext = route.MoveNext(out var following);
            if (!TryGetSprayTile(entity.Comp, gridId, grid, previous, next, hasNext ? following : null,
                    out var tile, out _, out var stopsWave, out _))
                return;

            tiles.Add(tile);
            if (stopsWave)
                return;

            previous = next;
            next = following;
        }
    }

    private bool TryGetRoute(
        EntityUid user,
        EntityCoordinates target,
        out EntityUid gridId,
        out Vector2i start,
        out Vector2i end)
    {
        start = default;
        end = default;
        gridId = default;
        var origin = Transform(user).Coordinates;
        if (!target.IsValid(EntityManager) ||
            _transform.GetMapId(origin.EntityId) != _transform.GetMapId(target.EntityId) ||
            _transform.GetGrid(origin) is not { } ownerGrid || !TryComp<MapGridComponent>(ownerGrid, out var grid))
        {
            return false;
        }

        gridId = ownerGrid;
        start = _map.TileIndicesFor(gridId, grid, origin);
        end = _map.TileIndicesFor(gridId, grid, target);
        return start != end;
    }

    private bool TryGetSprayTile(
        MCXenoAcidSprayComponent spray,
        EntityUid gridId,
        MapGridComponent grid,
        Vector2i previous,
        Vector2i next,
        Vector2i? following,
        out TileRef tile,
        out EntityUid? barricade,
        out bool stopsWave,
        out bool hitsTileObjects)
    {
        stopsWave = true;
        hitsTileObjects = false;
        barricade = GetBarricadeOnEdge(gridId, grid, previous, next);
        if (!_map.TryGetTileRef(gridId, grid, next, out tile) || tile.Tile.IsEmpty || _turf.IsSpace(tile))
            return false;

        if (barricade is not null)
            return false;

        barricade = GetBarricadeOnEdge(gridId, grid, next, previous);
        var farBarricade = barricade is null && following is { } outgoing
            ? GetBarricadeOnEdge(gridId, grid, next, outgoing)
            : null;
        var checkExit = following is not null && barricade is null && farBarricade is null;
        if (_turf.IsTileBlocked(tile, grid, _blockingCandidates, (System: this, Spray: spray, CheckExit: checkExit),
                static (uid, context) =>
                {
                    var (system, ability, checkExit) = context;
                    var entryMask = system._tag.HasTag(uid, ability.WallTag) ? CollisionGroup.Impassable : default;
                    if (!checkExit || system.HasComp<MarineComponent>(uid) || system.HasComp<XenoComponent>(uid) ||
                        system.HasComp<BarricadeComponent>(uid) || system._tag.HasTag(uid, ability.RazorwireTag))
                    {
                        return (entryMask, default);
                    }

                    return (entryMask,
                        CollisionGroup.Impassable | CollisionGroup.HighImpassable | CollisionGroup.BulletImpassable);
                }, out var exitBlocked))
        {
            return false;
        }

        hitsTileObjects = true;
        if (barricade is not null)
            return false;

        // A far-side barricade allows the current tile to be covered before the spray stops.
        barricade = farBarricade;
        stopsWave = !checkExit || exitBlocked;
        return true;
    }

    private EntityUid? GetBarricadeOnEdge(
        EntityUid gridId,
        MapGridComponent grid,
        Vector2i tile,
        Vector2i adjacentTile)
    {
        var edge = adjacentTile - tile;
        var anchored = _map.GetAnchoredEntitiesEnumerator(gridId, grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (!HasComp<BarricadeComponent>(uid) || EntityManager.IsQueuedForDeletion(uid.Value) ||
                (TryComp<DoorComponent>(uid, out var door) && door.State != DoorState.Closed))
            {
                continue;
            }

            // The tile offsets and an anchored barricade's rotation are both grid-relative.
            var facing = Transform(uid.Value).LocalRotation.GetDir().ToIntVec();
            if (facing.X * edge.X + facing.Y * edge.Y > 0)
                return uid.Value;
        }

        return null;
    }

    private struct SprayRoute
    {
        private readonly Vector2i _end;
        private readonly Vector2i _primary;
        private readonly Vector2i _secondary;
        private readonly int _major;
        private readonly int _minor;
        private Vector2i _tile;
        private int _error;
        private int _remaining;

        public SprayRoute(Vector2i start, Vector2i end, int maxTiles)
        {
            var offset = end - start;
            var dx = Math.Abs(offset.X);
            var dy = Math.Abs(offset.Y);
            var xStep = Vector2i.Right * Math.Sign(offset.X);
            var yStep = Vector2i.Up * Math.Sign(offset.Y);
            _end = end;
            _primary = dx >= dy ? xStep : yStep;
            _secondary = dx >= dy ? yStep : xStep;
            _major = Math.Max(dx, dy);
            _minor = Math.Min(dx, dy);
            _tile = start;
            _error = _major / 2;
            _remaining = maxTiles;
        }

        public bool MoveNext(out Vector2i tile)
        {
            tile = default;
            if (_remaining <= 0 || _tile == _end)
                return false;

            if (_error >= _major)
            {
                _error -= _major;
                _tile += _secondary;
            }
            else
            {
                _tile += _primary;
                _error += _minor;
            }

            _remaining--;
            tile = _tile;
            return true;
        }
    }
}
