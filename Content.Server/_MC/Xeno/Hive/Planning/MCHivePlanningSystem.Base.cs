using System.Linq;
using System.Numerics;
using Content.Server._MC.AI;
using Content.Shared._MC.Xeno.Abilities.General.PlaceStructure;
using Content.Shared._MC.Xeno.Construction;
using Content.Shared._MC.Xeno.Constructions.AcidWell;
using Content.Shared._MC.Xeno.Constructions.Silo;
using Content.Shared._MC.Xeno.Hive.Planning;
using Content.Shared._RMC14.Actions;
using Content.Shared._RMC14.Xenonids;
using Content.Shared._RMC14.Xenonids.Construction;
using Content.Shared._RMC14.Xenonids.Weeds;
using Content.Shared.Actions;
using Content.Shared.Doors.Components;
using Content.Shared.Maps;
using Content.Shared.NPC;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._MC.Xeno.Hive.Planning;

public sealed partial class MCHivePlanningSystem
{
    [Dependency] private readonly TurfSystem _turf = null!;
    [Dependency] private readonly MCXenoConstructionSystem _construction = null!;
    [Dependency] private readonly SharedXenoWeedsSystem _weeds = null!;
    [Dependency] private readonly MCXenoShelterSystem _shelter = null!;
    [Dependency] private readonly MCAIDemolitionSystem _demolition = null!;
    [Dependency] private readonly MCAISystem _ai = null!;
    [Dependency] private readonly MCAIFireHazardSystem _fire = null!;

    [Dependency] private readonly SharedRMCActionsSystem _rmcActions = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;

    private bool CanBuildWell(EntityUid uid, MCHivePlanPrototype strategy)
    {
        foreach (var ability in _rmcActions.GetActionsWithEvent<MCXenoPlaceStructureInstantActionEvent>(uid))
        {
            if (MetaData(ability).EntityPrototype?.ID == strategy.WellAction.Id &&
                _actions.GetEvent(ability) is MCXenoPlaceStructureInstantActionEvent action &&
                _actions.ValidAction(ability) && _plasma.HasPlasma(uid, action.Structure.PlasmaCost))
                return true;
        }

        return false;
    }

    private static readonly Vector2i[] Directions = [new(1, 0), new(0, 1), new(-1, 0), new(0, -1)];

    internal sealed record BaseSurvey(EntityUid Hive, EntityUid Grid, Vector2i Center, Vector2i? PreviousDepot,
        MCHivePlanPrototype Strategy, List<Vector2i> Origins, HashSet<Vector2i> SurveyCoverage,
        Dictionary<Vector2i, BaseTile> Tiles,
        Dictionary<EntityCoordinates, EntityUid> Reservations);

    internal readonly record struct BaseTile(EntityCoordinates Position, bool Reachable, bool CanBuild,
        bool CanPlant, bool Weeds, bool Source, bool Support, MCHiveOrder Built, EntityUid? Obstacle);

    internal IEnumerable<EntityUid> GetConstructionObstructions(EntityUid builder)
    {
        if (!HasComp<XenoConstructionComponent>(builder) ||
            !TryComp<MCHivePlanComponent>(_hives.GetHive(builder)?.Owner ?? builder, out var plan))
        {
            yield break;
        }

        var transform = Transform(builder);
        var range = _prototypes.Index(plan.Strategy).ConstructionObstructionRange;
        foreach (var (site, obstacle) in plan.Obstructions)
        {
            if (site.EntityId == transform.GridUid && !TerminatingOrDeleted(obstacle) &&
                _transform.InRange(Transform(obstacle).Coordinates, site, 0.5f) &&
                _transform.InRange(transform.Coordinates, site, range))
            {
                yield return obstacle;
            }
        }
    }

    internal EntityCoordinates? GetJellyDepot(EntityUid builder)
    {
        if (Transform(builder).GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var gridComp) ||
            !TryComp<MCHivePlanComponent>(_hives.GetHive(builder)?.Owner ?? builder, out var plan))
            return null;

        foreach (var (site, order) in plan.Sites)
        {
            if (order != MCHiveOrder.StockJelly || site.EntityId != grid)
                continue;

            var index = _maps.TileIndicesFor(grid, gridComp, site);
            if (_maps.TryGetTileRef(grid, gridComp, index, out var tile) && !tile.Tile.IsEmpty &&
                !_fire.IsNearFire(builder, grid, index, 1))
                return site;
        }

        return null;
    }

    private Vector2i? GetUsableJellyDepot(EntityUid builder, Entity<MapGridComponent> grid)
    {
        if (GetJellyDepot(builder) is not { } site)
            return null;

        var index = _maps.TileIndicesFor(grid, grid.Comp, site);
        var anchored = _maps.GetAnchoredEntitiesEnumerator(grid, grid.Comp, index);
        while (anchored.MoveNext(out var uid))
        {
            if (_demolition.IsConstructionObstruction(uid.Value))
                return null;
        }

        return index;
    }

    private bool? GetPlantingMode(EntityUid builder)
    {
        return TryComp<MCXenoPlantingWeedsComponent>(builder, out var planting) &&
            planting.Selected is { } selected && planting.Weeds.TryGetValue(selected, out var entry)
            ? entry.SemiWeedable : null;
    }

    private bool CanSeed(Entity<MapGridComponent> grid, Vector2i index, EntityCoordinates site, bool? semiWeedable,
        Entity<XenoWeedsComponent>? weeds)
    {
        return semiWeedable is { } mode && weeds is null &&
            _weeds.CanSpreadWeedsPopup(grid, index, null, mode, source: true) &&
            !_weeds.IsNodeBlockedByFixture(grid, site);
    }

    // The snapshot may predate a cleared weed bed, a new node or another builder finishing the site.
    private void RefreshGround(Entity<MCHiveMemberComponent> builder)
    {
        var member = builder.Comp;
        if (member.Order is not (MCHiveOrder.Plant or MCHiveOrder.BuildWall or MCHiveOrder.BuildDoor
            or MCHiveOrder.BuildWell))
            return;

        var order = GetGroundOrder(builder, member.Destination, member.Order);
        if (order == member.Order)
            return;

        ClearWorkReservation(builder);
        member.Order = order;
        member.WorkPosition = null;
        if (TryComp<MCHivePlanComponent>(_hives.GetHive(builder.Owner)?.Owner ?? builder.Owner, out var plan))
        {
            plan.SurveyCache.Clear();
        }
        _nextSurvey = TimeSpan.Zero;
    }

    private MCHiveOrder GetGroundOrder(EntityUid builder, EntityCoordinates site, MCHiveOrder order)
    {
        if (!TryComp<MapGridComponent>(site.EntityId, out var grid) ||
            _fire.IsNearFire(builder, site.EntityId, _maps.TileIndicesFor(site.EntityId, grid, site), 1) ||
            !_construction.CanPlace(builder, site, out _, needsWeeds: false))
            return MCHiveOrder.None;

        var weeds = _weeds.GetWeedsOnFloor((site.EntityId, grid), site);
        if (order != MCHiveOrder.Plant)
        {
            return weeds is { } bed && _shelter.CanShelterOn(builder, bed.Owner) ? order : MCHiveOrder.None;
        }

        var index = _maps.TileIndicesFor(site.EntityId, grid, site);
        return CanSeed((site.EntityId, grid), index, site, GetPlantingMode(builder), weeds)
            ? MCHiveOrder.Plant : MCHiveOrder.None;
    }

    private sealed record SurveyWalk(EntityUid Builder, BaseSurvey Survey, Vector2i Origin, bool? Planting);

    private readonly Queue<Vector2i> _frontier = new();
    private readonly HashSet<Vector2i> _visited = [];
    private SurveyWalk? _walk;

    // Read map and component state only on the simulation thread. The worker owns the resulting snapshot.
    private Vector2i SurveyBase(EntityUid builder, EntityUid hive, EntityUid grid, Vector2 position)
    {
        var plan = EnsureComp<MCHivePlanComponent>(hive);
        var gridComp = Comp<MapGridComponent>(grid);
        var strategy = _prototypes.Index(plan.Strategy);
        var origin = _maps.TileIndicesFor(grid, gridComp, new EntityCoordinates(grid, position));
        if (!plan.Centers.TryGetValue(grid, out var center) ||
            !_maps.TryGetTileRef(grid, gridComp, center, out var tile) || tile.Tile.IsEmpty)
        {
            center = origin;
            if (Transform(hive).GridUid == grid)
            {
                var home = _maps.TileIndicesFor(grid, gridComp, Transform(hive).Coordinates);
                if (_maps.TryGetTileRef(grid, gridComp, home, out var homeTile) && !homeTile.Tile.IsEmpty)
                {
                    center = home;
                }
            }

            var silos = EntityQueryEnumerator<MCXenoSiloComponent, TransformComponent>();
            while (silos.MoveNext(out var silo, out _, out var transform))
            {
                if (transform.GridUid != grid || !_hives.IsMember(silo, hive))
                    continue;

                center = _maps.TileIndicesFor(grid, gridComp, transform.Coordinates);
                break;
            }

            plan.Centers[grid] = center;
        }

        if (!_bases.TryGetValue((hive, grid), out var survey))
        {
            var previousDepot = GetUsableJellyDepot(builder, (grid, gridComp));
            var reservations = new Dictionary<EntityCoordinates, EntityUid>();
            foreach (var (site, reservation) in plan.Reservations)
            {
                if (reservation.Expires <= _timing.CurTime || !HasComp<ActiveNPCComponent>(reservation.Builder) ||
                    Transform(reservation.Builder).GridUid != site.EntityId ||
                    (_hives.GetHive(reservation.Builder)?.Owner ?? reservation.Builder) != hive)
                {
                    plan.Reservations.Remove(site);
                    continue;
                }

                if (site.EntityId == grid)
                {
                    reservations.Add(site, reservation.Builder);
                }
            }

            survey = new BaseSurvey(hive, grid, center, previousDepot, strategy, [], [], [], reservations);
            _bases.Add((hive, grid), survey);
        }

        // Nearby builders share a survey. A builder on a distant weed front contributes its own cave or field.
        if (survey.Tiles.ContainsKey(origin) && survey.SurveyCoverage.Contains(origin))
            return origin;

        _frontier.Clear();
        _visited.Clear();
        if (survey.Origins.Count == 0)
        {
            _frontier.Enqueue(center);
        }

        survey.Origins.Add(origin);
        var radius = strategy.ReuseSurveyRadius;
        for (var x = 1 - radius; x < radius; x++)
        {
            for (var y = 1 - radius; y < radius; y++)
            {
                var offset = new Vector2i(x, y);
                if (offset.LengthSquared < radius * radius)
                {
                    survey.SurveyCoverage.Add(origin + offset);
                }
            }
        }
        _frontier.Enqueue(origin);
        _walk = new SurveyWalk(builder, survey, origin, GetPlantingMode(builder));
        return origin;
    }

    private void ContinueSurvey(SurveyWalk walk)
    {
        var (builder, survey, origin, semiWeedable) = walk;
        var hive = survey.Hive;
        var grid = survey.Grid;
        var strategy = survey.Strategy;
        var center = survey.Center;
        if (!TryComp<MapGridComponent>(grid, out var gridComp) || TerminatingOrDeleted(grid) ||
            !TryComp<MCHivePlanComponent>(hive, out var plan) || TerminatingOrDeleted(hive) ||
            !TryComp<XenoComponent>(builder, out var xeno) || !HasComp<ActiveNPCComponent>(builder) ||
            !_mobs.IsAlive(builder) || Transform(builder).GridUid != grid ||
            (_hives.GetHive(builder)?.Owner ?? builder) != hive)
        {
            _walk = null;
            return;
        }

        var role = xeno.Role;
        var now = _timing.CurTime;
        if (plan.PruneSurveyCacheAt <= now)
        {
            foreach (var (key, entry) in plan.SurveyCache)
            {
                if (entry.Expires <= now)
                {
                    plan.SurveyCache.Remove(key);
                }
            }

            plan.PruneSurveyCacheAt = now + TimeSpan.FromSeconds(3);
        }

        var fire = _fire.GetTiles(grid, builder);
        var remaining = 16;
        while (_visited.Count < strategy.TileSurveyLimit && _frontier.TryDequeue(out var index))
        {
            if (!_visited.Add(index))
                continue;

            if (!survey.Tiles.TryGetValue(index, out var cell))
            {
                var key = (grid, index, semiWeedable, role);
                if (fire is not null && MCAIFireHazardSystem.IsNearFire(fire, index, 1))
                {
                    cell = new BaseTile(_maps.GridTileToLocal(grid, gridComp, index), false, false, false, false,
                        false, false, MCHiveOrder.None, null);
                }
                else if (plan.SurveyCache.TryGetValue(key, out var cached) && cached.Expires > now)
                {
                    cell = cached.Tile;
                }
                else
                {
                    cell = ReadTile(index);
                    plan.SurveyCache[key] = (cell, now + TimeSpan.FromSeconds(2));
                }

                survey.Tiles.Add(index, cell);
            }

            if (cell.Reachable || index == origin || index == center)
            {
                foreach (var direction in Directions)
                {
                    _frontier.Enqueue(index + direction);
                }
            }

            if (--remaining == 0)
                return;
        }

        _walk = null;

        BaseTile ReadTile(Vector2i index)
        {
            if (!_maps.TryGetTileRef(grid, gridComp, index, out var cell) || cell.Tile.IsEmpty)
                return default;

            var location = _maps.GridTileToLocal(grid, gridComp, index);
            var open = !_turf.IsTileBlocked(grid, index, MCAISystem.ApproachMask, gridComp);
            var weeds = _weeds.GetWeedsOnFloor((grid, gridComp), location);
            var friendly = weeds is null || _shelter.CanShelterOn(builder, weeds.Value.Owner);
            var source = _weeds.IsOnWeeds((grid, gridComp), location, sourceOnly: true);
            var build = open && friendly && _construction.CanPlace(builder, location, out _, needsWeeds: false);
            var plant = build && CanSeed((grid, gridComp), index, location, semiWeedable, weeds);
            var built = MCHiveOrder.None;
            var support = false;
            var permanentlyBlocked = false;
            EntityUid? obstacle = null;
            var anchored = _maps.GetAnchoredEntitiesEnumerator(grid, gridComp, index);
            while (anchored.MoveNext(out var uid))
            {
                if (!build && friendly && !source && _demolition.IsConstructionObstruction(uid.Value))
                {
                    var supportsConstruction = HasComp<XenoConstructionSupportComponent>(uid);
                    if ((!supportsConstruction || HasComp<MCAIWindowComponent>(uid) || HasComp<DoorComponent>(uid)) &&
                        _demolition.CanClearConstruction(builder, uid.Value))
                    {
                        obstacle ??= uid.Value;
                    }
                    else
                    {
                        permanentlyBlocked = true;
                    }
                }

                support |= HasComp<XenoConstructionSupportComponent>(uid);
                if (HasComp<MCXenoAcidWellComponent>(uid) && _shelter.CanShelterOn(builder, uid.Value))
                {
                    built = MCHiveOrder.BuildWell;
                    continue;
                }

                var id = MetaData(uid.Value).EntityPrototype?.ID;
                var structure = id == strategy.Wall.Id ? MCHiveOrder.BuildWall :
                    id == strategy.Door.Id ? MCHiveOrder.BuildDoor : MCHiveOrder.None;
                if (structure != MCHiveOrder.None && _shelter.CanShelterOn(builder, uid.Value))
                {
                    built = structure;
                }
            }

            var passable = open || built == MCHiveOrder.BuildDoor;
            return new BaseTile(location, passable, build, plant, friendly && weeds.HasValue,
                friendly && source, support, built, permanentlyBlocked ? null : obstacle);
        }
    }

    internal sealed record BaseLayout(BaseSurvey Survey, Dictionary<EntityCoordinates, MCHiveOrder> Blueprint,
        List<Site> Jobs, Dictionary<EntityCoordinates, EntityUid> Obstructions)
    {
        public readonly Dictionary<Vector2i, Dictionary<Vector2i, int>> Distances = [];
        public readonly Dictionary<EntityCoordinates, MCHiveOrder> Pending = [];
    }

    internal static BaseLayout PlanBase(BaseSurvey survey, bool buildsWells, bool makesJelly)
    {
        var center = survey.Center;
        var previousDepot = survey.PreviousDepot;
        var origins = survey.Origins;
        var tiles = survey.Tiles;
        var blueprint = new Dictionary<EntityCoordinates, MCHiveOrder>();
        var jobs = new List<Site>();
        var preparations = new List<(Vector2i Index, bool Well)>();
        var layout = new BaseLayout(survey, blueprint, jobs, []);

        Add(center, MCHiveOrder.Plant);
        // A depot only needs open floor. A weed node or a passing xeno can make the tile unsuitable for building.
        var keptDepot = makesJelly && previousDepot is { } depot && (depot - center).LengthSquared == 1 &&
            tiles.TryGetValue(depot, out var depotTile) && blueprint.TryAdd(depotTile.Position, MCHiveOrder.StockJelly);

        if (buildsWells)
        {
            var first = center + new Vector2i(1, 1);
            var second = center - new Vector2i(1, 1);
            var wells = 0;
            var radius = survey.Strategy.WellRadius;
            foreach (var index in tiles.Keys.Where(index => (index - center).LengthSquared <= radius * radius)
                         .OrderBy(index => (tiles[index].Built != MCHiveOrder.BuildWell,
                             index != first && index != second, (index - center).LengthSquared, index.X, index.Y)))
            {
                if (Add(index, MCHiveOrder.BuildWell) && ++wells == 2)
                {
                    break;
                }
            }
        }

        if (makesJelly && !keptDepot)
        {
            foreach (var dir in Directions)
            {
                if (AddDepot(center + dir))
                {
                    break;
                }
            }
        }

        foreach (var section in GetFortifications(survey))
        {
            foreach (var index in section.Tiles)
            {
                var door = index == section.Entrance;
                var supported = !door || Directions.Any(dir => tiles.GetValueOrDefault(index + dir).Support);
                var first = index - section.Normal;
                var second = index + section.Normal;
                var fromFirst = tiles.GetValueOrDefault(first).Reachable;
                var fromSecond = tiles.GetValueOrDefault(second).Reachable;
                Add(index, door ? MCHiveOrder.BuildDoor : MCHiveOrder.BuildWall,
                    fromFirst ? first : second, fromFirst && fromSecond ? second : null,
                    supported && (fromFirst || fromSecond));
            }
        }

        var nearNodes = new HashSet<Vector2i>();
        foreach (var (index, tile) in tiles)
        {
            if (!tile.Source)
                continue;

            for (var x = -3; x <= 3; x++)
            {
                for (var y = -3; y <= 3; y++)
                {
                    var offset = new Vector2i(x, y);
                    if (offset.LengthSquared < 16)
                    {
                        nearNodes.Add(index + offset);
                    }
                }
            }
        }
        // Let weeds spread onto reserved structure tiles from adjacent nodes.
        foreach (var (index, well) in preparations.OrderByDescending(site => site.Well))
        {
            if (Directions.Any(dir => tiles.TryGetValue(index + dir, out var tile) &&
                    (tile.Source || blueprint.GetValueOrDefault(tile.Position) == MCHiveOrder.Plant)))
                continue;

            foreach (var dir in Directions)
            {
                if (tiles.GetValueOrDefault(index + dir).CanPlant &&
                    Add(index + dir, MCHiveOrder.Plant, preparesWell: well))
                {
                    break;
                }
            }
        }

        foreach (var origin in origins)
        {
            var distances = GetWalkingDistances(layout, origin);
            var best = int.MaxValue;
            Vector2i? plantingSite = null;
            foreach (var (index, tile) in tiles)
            {
                if (!tile.CanPlant || blueprint.ContainsKey(tile.Position) ||
                    !distances.TryGetValue(index, out var steps))
                    continue;

                // Let nearby nodes spread naturally, but fill bare pockets when the front is farther away.
                var cost = steps + (nearNodes.Contains(index) ? 5 : 0);
                if (cost >= best)
                    continue;

                best = cost;
                plantingSite = index;
            }

            if (plantingSite is { } site)
            {
                Add(site, MCHiveOrder.Plant, expansion: true);
            }
        }

        foreach (var (site, order) in blueprint)
        {
            if (order == MCHiveOrder.StockJelly)
            {
                layout.Pending[site] = order;
            }
        }

        foreach (var job in jobs)
        {
            layout.Pending[job.Position] = job.Order;
        }

        return layout;

        bool AddDepot(Vector2i index)
        {
            return tiles.TryGetValue(index, out var tile) && tile.CanBuild && tile.Reachable &&
                blueprint.TryAdd(tile.Position, MCHiveOrder.StockJelly);
        }

        bool Add(Vector2i index, MCHiveOrder kind, Vector2i? approach = null,
            Vector2i? alternate = null, bool ready = true, bool expansion = false, bool preparesWell = false)
        {
            if (!tiles.TryGetValue(index, out var tile) || !tile.Position.EntityId.IsValid())
                return false;

            var complete = kind == MCHiveOrder.Plant ? tile.Weeds : tile.Built == kind;
            if (!complete && tile.Obstacle is null &&
                (!tile.CanBuild || (!tile.Weeds || kind == MCHiveOrder.Plant) && !tile.CanPlant))
                return false;

            if (!blueprint.TryAdd(tile.Position, kind))
                return false;

            if (complete || !ready)
                return true;

            if (tile.Obstacle is { } obstacle)
            {
                layout.Obstructions.Add(tile.Position, obstacle);
                return true;
            }

            if (!tile.Weeds && kind is MCHiveOrder.BuildWell or MCHiveOrder.BuildWall or MCHiveOrder.BuildDoor)
            {
                preparations.Add((index, kind == MCHiveOrder.BuildWell));
                return true;
            }

            jobs.Add(new Site(index, tile.Position, kind, expansion, approach, alternate, preparesWell));
            return true;
        }
    }
}
