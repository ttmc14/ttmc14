using System.Numerics;
using Content.Server.NPC.Components;
using Content.Server.NPC.Pathfinding;
using Content.Server.NPC.Systems;
using Content.Shared._RMC14.Areas;
using Content.Shared._RMC14.Entrenching;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._MC.AI;

/// <summary>
/// Routes agents across continuous floors and enforces optional home territories.
/// </summary>
public sealed partial class MCAIFloorNavigationSystem : EntitySystem
{
    private static readonly Vector2i[] Neighbors = [new(0, -1), new(1, 0), new(0, 1), new(-1, 0)];
    private const CollisionGroup Obstacles = CollisionGroup.MobMask | CollisionGroup.BarricadeImpassable;
    // Directional glass and folding barricades occupy a narrow strip along a tile edge.
    private const float BlockingArea = 0.01f;
    private const int SearchLimit = 1500;

    [Dependency] private AreaSystem _areas = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MCAISystem _ai = default!;
    [Dependency] private MCAIFireHazardSystem _fire = default!;
    [Dependency] private NPCSteeringSystem _steering = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedDoorSystem _doors = default!;
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private IGameTiming _timing = default!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCAITerritoryComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<MCAITerritoryComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnMapInit(Entity<MCAITerritoryComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.Home = Transform(ent).GridUid;
    }

    private void OnShutdown(Entity<MCAITerritoryComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent))
        {
            Stop(ent);
        }
    }

    /// <summary>
    /// Assigns a home grid and replaces the excluded areas, cancelling the old route.
    /// </summary>
    public void SetTerritory(EntityUid agent, EntityUid home, IEnumerable<EntProtoId> excluded, bool excludeUnmarked)
    {
        var territory = EnsureComp<MCAITerritoryComponent>(agent);
        territory.Home = home;
        territory.Excluded = new HashSet<EntProtoId>(excluded);
        territory.ExcludeUnmarked = excludeUnmarked;
        Stop(agent);
    }

    internal void Stop(EntityUid agent)
    {
        _steering.Unregister(agent);
        if (TryComp<MCAIFloorRouteComponent>(agent, out var route))
        {
            route.Steps.Clear();
            route.RetryAt = TimeSpan.Zero;
            route.Goal = null;
            route.DoorDeadline = null;
        }
    }

    internal bool CanTarget(EntityUid agent, EntityCoordinates destination)
    {
        if (!TryComp<MCAITerritoryComponent>(agent, out var territory))
            return true;

        if (_transform.GetGrid(destination) is not { } uid || !TryComp<MapGridComponent>(uid, out var grid))
            return false;

        var index = _maps.CoordinatesToTile(uid, grid, destination);
        return IsInside(agent) && HasFloor((uid, grid), index) &&
               Allowed(territory, _maps.GridTileToLocal(uid, grid, index));
    }

    internal bool IsInside(EntityUid agent)
    {
        return TryComp<MCAITerritoryComponent>(agent, out var territory) &&
               TryCurrent(agent, out var current) && Allowed(territory, current);
    }

    private bool TryCurrent(EntityUid agent, out EntityCoordinates current)
    {
        current = EntityCoordinates.Invalid;
        var xform = Transform(agent);
        if (xform.GridUid is not { } uid || !TryComp<MapGridComponent>(uid, out var grid) ||
            xform.Anchored || _containers.IsEntityInContainer(agent))
            return false;

        current = _maps.GridTileToLocal(uid, grid, _maps.CoordinatesToTile(uid, grid, xform.Coordinates));
        return true;
    }

    private bool Allowed(MCAITerritoryComponent territory, EntityCoordinates cell)
    {
        if (cell.EntityId != territory.Home)
            return false;

        if (!territory.ExcludeUnmarked && territory.Excluded.Count == 0)
            return true;

        return _areas.TryGetArea(cell, out _, out var area)
            ? !territory.Excluded.Contains(area.ID)
            : !territory.ExcludeUnmarked;
    }

    internal bool TryFindDeployment(Entity<MapGridComponent> grid, Vector2i origin, out EntityCoordinates position)
    {
        foreach (var offset in Neighbors)
        {
            var index = origin + offset;
            if (!HasFloor(grid, index) ||
                _turf.IsTileBlocked(grid, index, Obstacles, grid.Comp, minIntersectionArea: BlockingArea))
                continue;

            position = _maps.GridTileToLocal(grid, grid.Comp, index);
            return true;
        }

        position = EntityCoordinates.Invalid;
        return false;
    }

    private bool HasFloor(Entity<MapGridComponent> grid, Vector2i index)
    {
        return _maps.TryGetTileRef(grid, grid.Comp, index, out var tile) && !tile.Tile.IsEmpty;
    }

    private bool CanEnter(EntityUid agent, EntityCoordinates cell, PathFlags flags, bool open = false)
    {
        if (!TryComp<MapGridComponent>(cell.EntityId, out var grid))
            return false;

        var index = _maps.CoordinatesToTile(cell.EntityId, grid, cell);
        if (!HasFloor((cell.EntityId, grid), index) ||
            (flags & PathFlags.AvoidFire) != 0 && _fire.GetTiles(cell.EntityId, agent)?.Contains(index) == true)
            return false;

        return !_turf.IsTileBlocked(cell.EntityId, index, Obstacles, grid,
            minIntersectionArea: BlockingArea, ignore: Ignore);

        bool Ignore(EntityUid uid)
        {
            if (uid == agent)
                return true;

            if ((flags & PathFlags.Interact) == 0 || !TryComp<DoorComponent>(uid, out var door) ||
                HasComp<BarricadeComponent>(uid) &&
                TryComp<MCAITerritoryComponent>(agent, out var territory) && !territory.OpenBarricades)
                return false;

            if (!open)
            {
                return door.State is DoorState.Opening or DoorState.Closing ||
                       (door.ClickOpen || door.BumpOpen) && _doors.CanOpen(uid, door, agent);
            }

            _steering.TryOpenPathDoor(agent, uid);
            return false;
        }
    }

    internal void Patrol(EntityUid agent, float speed)
    {
        if (!TryComp<MCAITerritoryComponent>(agent, out var territory) ||
            !TryCurrent(agent, out var current) || !Allowed(territory, current) ||
            !TryComp<MapGridComponent>(current.EntityId, out var grid))
        {
            Stop(agent);
            return;
        }

        var route = EnsureComp<MCAIFloorRouteComponent>(agent);
        if (_timing.CurTime < route.RetryAt)
            return;

        if (route.Goal is { } goal)
        {
            if (Follow(agent, route, territory, PathFlags.Interact, speed))
                return;

            if (goal != current)
            {
                _ai.DeferDestination(agent, goal);
            }

            Stop(agent);
        }

        // Reservoir sampling gives each enabled floor tile an equal chance without storing a grid copy.
        var count = 0;
        var destination = EntityCoordinates.Invalid;
        foreach (var tile in _maps.GetAllTiles(current.EntityId, grid))
        {
            var next = _maps.GridTileToLocal(current.EntityId, grid, tile.GridIndices);
            if (next == current || !Allowed(territory, next) || _ai.RecentlyUnreachable(agent, next))
                continue;

            if (_random.Next(++count) == 0)
            {
                destination = next;
            }
        }

        if (count > 0)
        {
            if (CanEnter(agent, destination, PathFlags.Interact) &&
                Navigate(agent, destination, PathFlags.Interact, speed))
                return;

            _ai.DeferDestination(agent, destination);
        }

        Stop(agent);
        route.RetryAt = _timing.CurTime + TimeSpan.FromSeconds(0.5);
    }

    internal bool Navigate(EntityUid agent, EntityCoordinates? target, PathFlags flags, float speed = 1f)
    {
        var territory = CompOrNull<MCAITerritoryComponent>(agent);
        var gridId = target is { } destination ? _transform.GetGrid(destination) : territory?.Home;
        if (gridId is not { } uid || !TryComp<MapGridComponent>(uid, out var grid) ||
            Transform(uid).MapID != Transform(agent).MapID || !TryCurrent(agent, out var start))
        {
            Stop(agent);
            return false;
        }

        EntityCoordinates? goal = target is { } point
            ? _maps.GridTileToLocal(uid, grid, _maps.CoordinatesToTile(uid, grid, point))
            : null;
        if (goal is null && territory is { ExcludeUnmarked: true } && !HasEnabledArea(uid, territory))
            return false;

        var route = EnsureComp<MCAIFloorRouteComponent>(agent);
        if (route.Goal != goal)
        {
            route.Steps.Clear();
            route.Goal = goal;
            route.DoorDeadline = null;
            route.RetryAt = TimeSpan.Zero;
        }

        if (_timing.CurTime < route.RetryAt)
            return false;

        var limit = goal is null ? null : territory;
        if (Follow(agent, route, limit, flags, speed))
            return true;

        if (!FindRoute(agent, route, (uid, grid), start, goal, territory, flags))
        {
            _steering.Unregister(agent);
            route.RetryAt = _timing.CurTime + TimeSpan.FromSeconds(1);
            return false;
        }

        return Follow(agent, route, limit, flags, speed);
    }

    private bool HasEnabledArea(EntityUid home, MCAITerritoryComponent territory)
    {
        if (!TryComp<AreaGridComponent>(home, out var areas))
            return false;

        foreach (var area in _areas.GetMappedAreas(areas))
        {
            if (!territory.Excluded.Contains(area.Id))
                return true;
        }

        return false;
    }

    private bool Follow(EntityUid agent, MCAIFloorRouteComponent route, MCAITerritoryComponent? limit,
        PathFlags flags, float speed)
    {
        while (route.Steps.TryPeek(out var step))
        {
            var xform = Transform(agent);
            if (!step.IsValid(EntityManager) || !xform.Coordinates.TryDistance(EntityManager, step, out var distance) ||
                distance > 1.55f || limit is not null && !Allowed(limit, step))
                break;

            if (xform.GridUid == step.EntityId && distance < 0.12f)
            {
                route.Steps.Pop();
                continue;
            }

            if (!CanEnter(agent, step, flags, open: true))
            {
                _steering.Unregister(agent);
                if (!CanEnter(agent, step, flags))
                    break;

                route.DoorDeadline ??= _timing.CurTime + TimeSpan.FromSeconds(3);
                if (_timing.CurTime < route.DoorDeadline)
                    return true;

                _ai.DeferDestination(agent, step);

                break;
            }

            route.DoorDeadline = null;
            if (_steering.RegisterFloorStep(agent, step, speed) != SteeringStatus.NoPath)
                return true;

            _ai.DeferDestination(agent, step);
            break;
        }

        if (route.Steps.Count > 0)
        {
            route.Steps.Clear();
            route.DoorDeadline = null;
            _steering.Unregister(agent);
        }

        return false;
    }

    // FTL landing does not create docking portals. Project each step onto the destination grid first,
    // then onto the current floor and adjacent grids. Keys retain both grid identity and local position.
    private bool FindRoute(EntityUid agent, MCAIFloorRouteComponent route, Entity<MapGridComponent> home,
        EntityCoordinates start, EntityCoordinates? goal, MCAITerritoryComponent? territory, PathFlags flags)
    {
        var frontier = new PriorityQueue<EntityCoordinates, float>();
        var parents = new Dictionary<EntityCoordinates, EntityCoordinates>();
        var costs = new Dictionary<EntityCoordinates, int> { [start] = 0 };
        var bounds = home.Comp.LocalAABB;
        var background = HasComp<MapComponent>(home);
        frontier.Enqueue(start, 0);
        while (costs.Count < SearchLimit && frontier.TryDequeue(out var cell, out _))
        {
            if (goal is { } end ? cell == end : territory is not null && Allowed(territory, cell))
            {
                while (cell != start)
                {
                    route.Steps.Push(cell);
                    cell = parents[cell];
                }

                return true;
            }

            var cost = costs[cell] + 1;
            foreach (var offset in Neighbors)
            {
                var world = _transform.ToMapCoordinates(cell.Offset(offset));
                var local = _transform.WithEntityId(cell.Offset(offset), home.Owner).Position;
                var index = _maps.WorldToTile(home, home.Comp, world.Position);
                var floor = home;
                if ((background && territory is null) || !HasFloor(home, index))
                {
                    if (territory is not null && goal is not null ||
                        !_maps.TryFindGridAt(world, out var other, out var grid))
                        continue;

                    floor = (other, grid);
                    index = _maps.WorldToTile(other, grid, world.Position);
                }

                var next = _maps.GridTileToLocal(floor, floor.Comp, index);
                if (costs.GetValueOrDefault(next, int.MaxValue) <= cost ||
                    territory is not null && goal is not null && !Allowed(territory, next) ||
                    _ai.RecentlyUnreachable(agent, next) ||
                    !CanEnter(agent, next, flags))
                    continue;

                parents[next] = cell;
                costs[next] = cost;
                var nearest = goal?.Position ?? Vector2.Clamp(local, bounds.BottomLeft, bounds.TopRight);
                frontier.Enqueue(next, cost + Vector2.Distance(local, nearest));
            }
        }

        return false;
    }
}
