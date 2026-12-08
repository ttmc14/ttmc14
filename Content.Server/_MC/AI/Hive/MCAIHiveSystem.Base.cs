using System.Linq;
using System.Numerics;
using Content.Shared._MC.Xeno.Abilities.General.PlaceStructure;
using Content.Shared._MC.Xeno.Construction;
using Content.Shared._MC.Xeno.Constructions.AcidWell;
using Content.Shared._MC.Xeno.Constructions.Silo;
using Content.Shared._RMC14.Actions;
using Content.Shared._RMC14.Xenonids.Construction;
using Content.Shared._RMC14.Xenonids.Weeds;
using Content.Shared.Actions;
using Content.Shared.Doors.Components;
using Content.Shared.Maps;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._MC.AI.Hive;

public sealed partial class MCAIHiveSystem
{
    [Dependency] private readonly TurfSystem _turf = null!;
    [Dependency] private readonly MCXenoConstructionSystem _construction = null!;
    [Dependency] private readonly SharedXenoWeedsSystem _weeds = null!;
    [Dependency] private readonly MCAIXenoShelterSystem _shelter = null!;
    [Dependency] private readonly MCAIDemolitionSystem _demolition = null!;

    [Dependency] private readonly SharedRMCActionsSystem _rmcActions = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;

    private bool CanBuildWell(EntityUid uid)
    {
        foreach (var ability in _rmcActions.GetActionsWithEvent<MCXenoPlaceStructureInstantActionEvent>(uid))
        {
            if (MetaData(ability).EntityPrototype?.ID == "MCActionXenoPlaceAcidWell" &&
                _actions.GetEvent(ability) is MCXenoPlaceStructureInstantActionEvent action &&
                _actions.ValidAction(ability) && _plasma.HasPlasma(uid, action.Structure.PlasmaCost))
                return true;
        }

        return false;
    }

    private static readonly Vector2i[] Directions = [new(1, 0), new(0, 1), new(-1, 0), new(0, -1)];

    private sealed record BaseSurvey(EntityUid Hive, EntityUid Grid, Vector2i Center, List<Vector2i> Origins,
        Dictionary<Vector2i, BaseTile> Tiles);

    private readonly record struct BaseTile(EntityCoordinates Position, bool Reachable, bool CanBuild,
        bool CanPlant, bool Weeds, bool Source, bool Support, MCAIHiveOrder Built, EntityUid? Obstacle);

    internal IEnumerable<EntityUid> GetConstructionObstructions(EntityUid builder)
    {
        if (!HasComp<XenoConstructionComponent>(builder) ||
            !TryComp<MCAIHivePlanComponent>(_hives.GetHive(builder)?.Owner ?? builder, out var plan))
            yield break;

        var transform = Transform(builder);
        foreach (var (site, obstacle) in plan.Obstructions)
        {
            if (site.EntityId == transform.GridUid && !TerminatingOrDeleted(obstacle) &&
                Transform(obstacle).Coordinates.InRange(EntityManager, site, 0.5f) &&
                transform.Coordinates.InRange(EntityManager, site, 14f))
                yield return obstacle;
        }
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
    private void RefreshGround(Entity<MCAIHiveMemberComponent> builder)
    {
        var member = builder.Comp;
        if (member.Order is not (MCAIHiveOrder.Plant or MCAIHiveOrder.BuildWall or MCAIHiveOrder.BuildDoor
            or MCAIHiveOrder.BuildWell))
            return;

        var order = GetGroundOrder(builder, member.Destination, member.Order);
        if (order == member.Order)
            return;

        member.Order = order;
        member.WorkPosition = null;
        _nextSurvey = TimeSpan.Zero;
    }

    private MCAIHiveOrder GetGroundOrder(EntityUid builder, EntityCoordinates site, MCAIHiveOrder order)
    {
        if (!TryComp<MapGridComponent>(site.EntityId, out var grid) ||
            !_construction.CanPlace(builder, site, out _, needsWeeds: false))
            return MCAIHiveOrder.None;

        var weeds = _weeds.GetWeedsOnFloor((site.EntityId, grid), site);
        if (order != MCAIHiveOrder.Plant)
        {
            return weeds is { } bed && _shelter.CanShelterOn(builder, bed.Owner) ? order : MCAIHiveOrder.None;
        }

        var index = _maps.TileIndicesFor(site.EntityId, grid, site);
        return CanSeed((site.EntityId, grid), index, site, GetPlantingMode(builder), weeds)
            ? MCAIHiveOrder.Plant : MCAIHiveOrder.None;
    }

    // Read map and component state only on the simulation thread. The worker owns the resulting snapshot.
    private Vector2i SurveyBase(EntityUid builder, EntityUid hive, EntityUid grid, Vector2 position)
    {
        var plan = EnsureComp<MCAIHivePlanComponent>(hive);
        var gridComp = Comp<MapGridComponent>(grid);
        var origin = _maps.TileIndicesFor(grid, gridComp, new EntityCoordinates(grid, position));
        if (!plan.Centers.TryGetValue(grid, out var center) ||
            !_maps.TryGetTileRef(grid, gridComp, center, out var tile) || tile.Tile.IsEmpty)
        {
            center = origin;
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
            survey = new BaseSurvey(hive, grid, center, [], []);
            _bases.Add((hive, grid), survey);
            _surveyedBases.Add((hive, grid));
        }

        // Nearby builders share a survey. A builder on a distant weed front contributes its own cave or field.
        if (survey.Tiles.ContainsKey(origin) && survey.Origins.Any(other => (other - origin).LengthSquared < 64))
            return origin;

        var queue = new Queue<Vector2i>();
        if (survey.Origins.Count == 0)
        {
            queue.Enqueue(center);
        }

        survey.Origins.Add(origin);
        queue.Enqueue(origin);
        var visited = new HashSet<Vector2i>();
        var semiWeedable = GetPlantingMode(builder);
        while (visited.Count < 512 && queue.TryDequeue(out var index))
        {
            if (!visited.Add(index))
                continue;

            if (!survey.Tiles.TryGetValue(index, out var cell))
            {
                cell = ReadTile(index);
                survey.Tiles.Add(index, cell);
            }

            if (!cell.Reachable && index != origin && index != center)
                continue;

            foreach (var direction in Directions)
            {
                queue.Enqueue(index + direction);
            }
        }

        return origin;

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
            var built = MCAIHiveOrder.None;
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
                        obstacle ??= uid.Value;
                    else
                        permanentlyBlocked = true;
                }

                support |= HasComp<XenoConstructionSupportComponent>(uid);
                if (HasComp<MCXenoAcidWellComponent>(uid) && _shelter.CanShelterOn(builder, uid.Value))
                {
                    built = MCAIHiveOrder.BuildWell;
                    continue;
                }

                var structure = MetaData(uid.Value).EntityPrototype?.ID switch
                {
                    "MCWallXenoResinThick" => MCAIHiveOrder.BuildWall,
                    "MCDoorXenoResinThick" => MCAIHiveOrder.BuildDoor,
                    _ => MCAIHiveOrder.None,
                };
                if (structure != MCAIHiveOrder.None && _shelter.CanShelterOn(builder, uid.Value))
                {
                    built = structure;
                }
            }

            var passable = open || built == MCAIHiveOrder.BuildDoor;
            return new BaseTile(location, passable, build, plant, friendly && weeds.HasValue,
                friendly && source, support, built, permanentlyBlocked ? null : obstacle);
        }
    }

    private sealed record BaseLayout(BaseSurvey Survey, Dictionary<EntityCoordinates, MCAIHiveOrder> Blueprint,
        List<Site> Jobs, Dictionary<EntityCoordinates, EntityUid> Obstructions)
    {
        public readonly Dictionary<Vector2i, Dictionary<Vector2, int>> Distances = [];
    }

    private static BaseLayout PlanBase(BaseSurvey survey, bool buildsWells, bool makesJelly)
    {
        var (_, _, center, origins, tiles) = survey;
        var blueprint = new Dictionary<EntityCoordinates, MCAIHiveOrder>();
        var jobs = new List<Site>();
        var preparations = new List<(Vector2i Index, bool Well)>();
        var layout = new BaseLayout(survey, blueprint, jobs, []);

        Add(center, MCAIHiveOrder.Plant);

        if (buildsWells)
        {
            var first = center + new Vector2i(1, 1);
            var second = center - new Vector2i(1, 1);
            var wells = 0;
            foreach (var index in tiles.Keys.Where(index => (index - center).LengthSquared <= 9)
                         .OrderBy(index => (tiles[index].Built != MCAIHiveOrder.BuildWell,
                             index != first && index != second, (index - center).LengthSquared, index.X, index.Y)))
            {
                if (Add(index, MCAIHiveOrder.BuildWell) && ++wells == 2)
                    break;
            }
        }

        if (makesJelly)
        {
            foreach (var dir in Directions)
            {
                var index = center + dir;
                if (tiles.GetValueOrDefault(index).CanBuild && Add(index, MCAIHiveOrder.StockJelly))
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
                Add(index, door ? MCAIHiveOrder.BuildDoor : MCAIHiveOrder.BuildWall,
                    fromFirst ? first : second, fromFirst && fromSecond ? second : null,
                    supported && (fromFirst || fromSecond));
            }
        }

        var nodes = tiles.Where(pair => pair.Value.Source).Select(pair => pair.Key).ToArray();
        // Let weeds spread onto reserved structure tiles from adjacent nodes.
        foreach (var (index, well) in preparations.OrderByDescending(site => site.Well))
        {
            if (Directions.Any(dir => tiles.TryGetValue(index + dir, out var tile) &&
                    (tile.Source || blueprint.GetValueOrDefault(tile.Position) == MCAIHiveOrder.Plant)))
                continue;

            foreach (var dir in Directions)
            {
                if (tiles.GetValueOrDefault(index + dir).CanPlant &&
                    Add(index + dir, MCAIHiveOrder.Plant, preparesWell: well))
                    break;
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
                    !distances.TryGetValue(tile.Position.Position, out var steps))
                    continue;

                // Let nearby nodes spread naturally, but fill bare pockets when the front is farther away.
                var cost = steps + (nodes.Any(node => (node - index).LengthSquared < 16) ? 5 : 0);
                if (cost >= best)
                    continue;

                best = cost;
                plantingSite = index;
            }

            if (plantingSite is { } site)
            {
                Add(site, MCAIHiveOrder.Plant, expansion: true);
            }
        }

        return layout;

        bool Add(Vector2i index, MCAIHiveOrder kind, Vector2i? approach = null,
            Vector2i? alternate = null, bool ready = true, bool expansion = false, bool preparesWell = false)
        {
            if (!tiles.TryGetValue(index, out var tile) || !tile.Position.EntityId.IsValid())
                return false;

            var complete = kind == MCAIHiveOrder.Plant ? tile.Weeds : tile.Built == kind;
            if (!complete && tile.Obstacle is null &&
                (!tile.CanBuild || (!tile.Weeds || kind == MCAIHiveOrder.Plant) && !tile.CanPlant))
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

            if (!tile.Weeds && kind is MCAIHiveOrder.BuildWell or MCAIHiveOrder.BuildWall or MCAIHiveOrder.BuildDoor)
            {
                preparations.Add((index, kind == MCAIHiveOrder.BuildWell));
                return true;
            }

            var work = approach is { } adjacent ? tiles[adjacent].Position.Position : (Vector2?) null;
            var other = alternate is { } opposite ? tiles[opposite].Position.Position : (Vector2?) null;
            jobs.Add(new Site(tile.Position, kind, expansion, work, other, preparesWell));
            return true;
        }
    }
}
