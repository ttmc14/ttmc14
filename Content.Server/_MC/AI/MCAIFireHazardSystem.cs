using System.Numerics;
using Content.Shared._RMC14.Atmos;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Server._MC.AI;

/// <summary>
/// Provides a read-only snapshot of burning grid tiles to navigation and planning.
/// </summary>
public sealed class MCAIFireHazardSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly SharedMapSystem _maps = null!;

    private IReadOnlyDictionary<EntityUid, HashSet<Vector2i>> _snapshot =
        new Dictionary<EntityUid, HashSet<Vector2i>>();
    private TimeSpan? _sampledAt;

    internal IReadOnlySet<Vector2i>? GetTiles(EntityUid grid)
    {
        if (_sampledAt == _timing.CurTime)
            return _snapshot.GetValueOrDefault(grid);

        var tiles = new Dictionary<EntityUid, HashSet<Vector2i>>();
        var query = EntityQueryEnumerator<TileFireComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var transform))
        {
            if (!transform.Anchored || TerminatingOrDeleted(uid) || transform.GridUid is not { } gridUid ||
                !TryComp<MapGridComponent>(gridUid, out var gridComp))
                continue;

            if (!tiles.TryGetValue(gridUid, out var existing))
            {
                existing = new HashSet<Vector2i>();
                tiles.Add(gridUid, existing);
            }

            existing.Add(_maps.TileIndicesFor(gridUid, gridComp, transform.Coordinates));
        }

        _snapshot = tiles;
        _sampledAt = _timing.CurTime;
        return _snapshot.GetValueOrDefault(grid);
    }

    internal bool IsProtected(EntityUid uid) => HasComp<RMCImmuneToFireTileDamageComponent>(uid);

    internal bool IsNearFire(EntityUid grid, Vector2i tile, int radius)
    {
        return GetTiles(grid) is { } fire && IsNearFire(fire, tile, radius);
    }

    internal static bool IsNearFire(IReadOnlySet<Vector2i> fire, Vector2i tile, int radius)
    {
        for (var x = -radius; x <= radius; x++)
        {
            for (var y = -radius; y <= radius; y++)
            {
                if (fire.Contains(tile + new Vector2i(x, y)))
                    return true;
            }
        }

        return false;
    }

    internal bool CrossesFire(EntityUid uid, EntityCoordinates destination)
    {
        var transform = Transform(uid);
        if (transform.GridUid is not { } grid || GetTiles(grid) is not { } fire ||
            !TryComp<MapGridComponent>(grid, out var gridComp) || IsProtected(uid))
            return false;

        var start = _transform.WithEntityId(transform.Coordinates, grid).Position;
        var end = _transform.WithEntityId(destination, grid).Position;
        var origin = _maps.LocalToTile(grid, gridComp, new EntityCoordinates(grid, start));
        if (fire.Contains(origin))
            return false;

        var samples = (int) MathF.Ceiling(Vector2.Distance(start, end) * 4f);
        for (var i = 1; i <= samples; i++)
        {
            var sample = new EntityCoordinates(grid, Vector2.Lerp(start, end, (float) i / samples));
            if (fire.Contains(_maps.LocalToTile(grid, gridComp, sample)))
                return true;
        }

        return false;
    }
}
