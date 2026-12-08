using System.Linq;
using System.Numerics;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server._MC.AI.Hive;

public sealed partial class MCAIHiveSystem
{
    private static List<Assignment> PlanOrders(List<Unit> units, Dictionary<(EntityUid, EntityUid), BaseLayout> layouts,
        Dictionary<EntityUid, Dictionary<EntProtoId, int>> rosters)
    {
        var orders = new List<Assignment>(units.Count);
        var claimed = new HashSet<EntityCoordinates>();
        foreach (var group in units.GroupBy(unit => (unit.Hive, unit.Grid)))
        {
            claimed.Clear();
            var layout = layouts.GetValueOrDefault(group.Key);
            rosters.TryGetValue(group.Key.Hive, out var counts);
            foreach (var unit in group.OrderBy(unit => unit.Uid.Id))
            {
                var order = unit.Available && layout is { Jobs.Count: > 0 }
                    ? ChooseWork(unit, layout, claimed)
                    : new Assignment(unit, MCAIHiveOrder.None, unit.Position);
                if (unit.Choices.Length > 0 && counts is not null)
                {
                    order = order with { Caste = ChooseEvolution(unit, counts) };
                }

                orders.Add(order);
            }
        }

        return orders;
    }

    private static Dictionary<Vector2, int> GetWalkingDistances(BaseLayout layout, Vector2i origin)
    {
        if (layout.Distances.TryGetValue(origin, out var cached))
            return cached;

        var tiles = layout.Survey.Tiles;
        var distances = new Dictionary<Vector2, int> { [tiles[origin].Position.Position] = 0 };
        var queue = new Queue<Vector2i>();
        queue.Enqueue(origin);
        while (queue.TryDequeue(out var index))
        {
            var steps = distances[tiles[index].Position.Position] + 1;
            foreach (var direction in Directions)
            {
                var next = index + direction;
                if (!tiles.TryGetValue(next, out var tile) || !tile.Reachable ||
                    !distances.TryAdd(tile.Position.Position, steps))
                    continue;

                queue.Enqueue(next);
            }
        }

        layout.Distances.Add(origin, distances);
        return distances;
    }

    private static Assignment ChooseWork(Unit unit, BaseLayout layout, HashSet<EntityCoordinates> claimed)
    {
        var distances = GetWalkingDistances(layout, unit.Tile);
        var assignment = new Assignment(unit, MCAIHiveOrder.None, unit.Position);
        (int Priority, int Steps, bool Plant, bool Expansion, bool Changed, float Distance)? best = null;
        foreach (var site in layout.Jobs)
        {
            if (claimed.Contains(site.Position) || unit.Excluded?.Contains(site.Position) == true ||
                site.Order == MCAIHiveOrder.BuildWell && !unit.WellReady ||
                site.Order == MCAIHiveOrder.StockJelly && !unit.JellyReady)
                continue;

            Consider(site, site.WorkPosition);
            if (site.AlternatePosition.HasValue)
            {
                Consider(site, site.AlternatePosition);
            }
        }

        if (best.HasValue)
        {
            claimed.Add(new EntityCoordinates(unit.Grid, assignment.Destination));
        }

        return assignment;

        void Consider(Site site, Vector2? approach)
        {
            var point = approach ?? site.Position.Position;
            if (!distances.TryGetValue(point, out var steps) ||
                unit.Excluded?.Contains(new EntityCoordinates(unit.Grid, point)) == true)
                return;

            var priority = site switch
            {
                { Order: MCAIHiveOrder.BuildWell } => 0,
                { PreparesWell: true } => 1,
                { Order: MCAIHiveOrder.StockJelly } => 2,
                _ => 3,
            };
            var rank = (priority, steps, site.Order == MCAIHiveOrder.Plant, site.Expansion,
                site.Position != unit.PreviousSite, Vector2.DistanceSquared(unit.Position, point));
            if (best is { } current && rank.CompareTo(current) >= 0)
                return;

            best = rank;
            assignment = new Assignment(unit, site.Order, site.Position.Position, WorkPosition: approach);
        }
    }
}
