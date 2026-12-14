using System.Numerics;
using Content.Shared._MC.Fire.Components;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly.Components;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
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

    [Dependency] private readonly MCSharedXenoHiveSystem _hives = null!;

    private readonly List<(MapCoordinates Position, EntityUid? Hive)> _sources = [];
    private readonly Dictionary<(EntityUid Grid, EntityUid? Hive), HashSet<Vector2i>?> _tiles = [];
    private GameTick? _sampledAt;
    private int _sourceCount;

    internal IReadOnlySet<Vector2i>? GetTiles(EntityUid grid, EntityUid observer)
    {
        var count = Count<TileFireComponent>();
        if (_sampledAt != _timing.CurTick || _sourceCount != count)
        {
            _sourceCount = count;
            _sampledAt = _timing.CurTick;
            _tiles.Clear();
            _sources.Clear();
            var query = EntityQueryEnumerator<TileFireComponent, TransformComponent>();
            while (query.MoveNext(out var uid, out _, out var transform))
            {
                if (transform.Anchored && !TerminatingOrDeleted(uid) && transform.GridUid is not null)
                {
                    _sources.Add((_transform.ToMapCoordinates(transform.Coordinates), _hives.GetHive(uid)?.Owner));
                }
            }
        }

        if (_sources.Count == 0 || IsProtected(observer))
            return null;

        var hive = _hives.GetHive(observer)?.Owner;
        var key = (grid, hive);
        if (_tiles.TryGetValue(key, out var cached))
            return cached;

        if (!TryComp<MapGridComponent>(grid, out var gridComp))
            return null;

        // Workers retain the previous sets until their path requests finish.
        var map = Transform(grid).MapID;
        HashSet<Vector2i>? tiles = null;
        foreach (var (position, owner) in _sources)
        {
            if (position.MapId != map || owner is not null && owner == hive)
                continue;

            (tiles ??= []).Add(_maps.WorldToTile(grid, gridComp, position.Position));
        }

        _tiles.Add(key, tiles);
        return tiles;
    }

    internal bool IsProtected(EntityUid uid)
    {
        return HasComp<RMCImmuneToFireTileDamageComponent>(uid) || HasComp<MCFireImmunityComponent>(uid) ||
               HasComp<MCXenoResinJellyFireproofComponent>(uid);
    }

    internal bool IsStandingInFire(EntityUid uid)
    {
        var transform = Transform(uid);
        if (transform.GridUid is not { } grid || GetTiles(grid, uid) is not { } fire ||
            !TryComp<MapGridComponent>(grid, out var floor))
            return false;

        var tile = _maps.TileIndicesFor(grid, floor, transform.Coordinates);
        return IsStandingInFire(uid, fire, tile);
    }

    internal bool IsStandingInFire(EntityUid uid, IReadOnlySet<Vector2i> fire, Vector2i tile)
    {
        // A moving xeno can still overlap the flame after its center crosses the tile boundary.
        return fire.Contains(tile) || HasComp<SteppingOnFireComponent>(uid) && IsNearFire(fire, tile, 1);
    }

    internal bool IsNearFire(EntityUid observer, EntityUid grid, Vector2i tile, int radius)
    {
        return GetTiles(grid, observer) is { } fire && IsNearFire(fire, tile, radius);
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
        if (transform.GridUid is not { } grid || GetTiles(grid, uid) is not { } fire ||
            !TryComp<MapGridComponent>(grid, out var gridComp))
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
