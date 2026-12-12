using System.Linq;
using System.Numerics;
using Content.Shared._MC.Xeno.Hive.Planning;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server._MC.Xeno.Hive.Planning;

public sealed partial class MCHivePlanningSystem
{
    private static List<Assignment> PlanOrders(List<Unit> units, Dictionary<EntityUid, BaseLayout> layouts,
        Dictionary<EntProtoId, int>? counts, MCHivePlanPrototype strategy, Dictionary<EntityUid, RaidSurvey> raids)
    {
        var orders = new List<Assignment>(units.Count);
        var claimed = new HashSet<EntityCoordinates>();
        var miners = new HashSet<EntityUid>();
        var responders = new Dictionary<EntityCoordinates, int>();
        foreach (var group in units.GroupBy(unit => unit.Grid))
        {
            claimed.Clear();
            miners.Clear();
            responders.Clear();
            var layout = layouts.GetValueOrDefault(group.Key);
            var raid = raids.GetValueOrDefault(group.Key);
            foreach (var unit in group.OrderBy(unit => unit.Uid.Id))
            {
                var order = unit.Available && layout is { Jobs.Count: > 0 }
                    ? ChooseWork(unit, layout, claimed)
                    : new Assignment(unit, MCHiveOrder.None, unit.Position);
                if (unit.Choices.Length > 0 && counts is not null)
                {
                    order = order with { Caste = ChooseEvolution(unit, counts, strategy) };
                }

                if (unit.Raider && raid is not null)
                {
                    order = ChooseRaidOrder(order, raid, miners, responders);
                }

                orders.Add(order);
            }
        }

        return orders;
    }

    private static Dictionary<Vector2i, int> GetWalkingDistances(BaseLayout layout, Vector2i origin)
    {
        if (layout.Distances.TryGetValue(origin, out var cached))
            return cached;

        var tiles = layout.Survey.Tiles;
        var distances = new Dictionary<Vector2i, int> { [origin] = 0 };
        var queue = new Queue<Vector2i>();
        queue.Enqueue(origin);
        while (queue.TryDequeue(out var index))
        {
            var steps = distances[index] + 1;
            foreach (var direction in Directions)
            {
                var next = index + direction;
                if (!tiles.TryGetValue(next, out var tile) || !tile.Reachable ||
                    !distances.TryAdd(next, steps))
                    continue;

                queue.Enqueue(next);
            }
        }

        layout.Distances.Add(origin, distances);
        return distances;
    }

    internal static Assignment ChooseWork(Unit unit, BaseLayout layout, HashSet<EntityCoordinates> claimed)
    {
        var distances = GetWalkingDistances(layout, unit.Tile);
        var assignment = new Assignment(unit, MCHiveOrder.None, unit.Position);
        (bool Changed, int Priority, int Steps, bool Plant, bool Expansion, float Distance)? best = null;
        foreach (var site in layout.Jobs)
        {
            if (claimed.Contains(site.Position) || unit.Excluded?.Contains(site.Position) == true ||
                layout.Survey.Reservations.TryGetValue(site.Position, out var owner) && owner != unit.Uid ||
                site.Order == MCHiveOrder.BuildWell && !unit.WellReady)
                continue;

            Consider(site, site.WorkTile);
            if (site.AlternateTile.HasValue)
            {
                Consider(site, site.AlternateTile);
            }
        }

        if (best.HasValue)
        {
            claimed.Add(new EntityCoordinates(unit.Grid, assignment.Destination));
        }

        return assignment;

        void Consider(Site site, Vector2i? approach)
        {
            var index = approach ?? site.Index;
            if (!distances.TryGetValue(index, out var steps))
                return;

            var point = layout.Survey.Tiles[index].Position.Position;
            if (unit.Excluded?.Contains(new EntityCoordinates(unit.Grid, point)) == true)
                return;

            var priority = site switch
            {
                { Order: MCHiveOrder.BuildWell } => 0,
                { PreparesWell: true } => 1,
                _ => 2,
            };
            var rank = (site.Position != unit.PreviousSite, priority, steps, site.Order == MCHiveOrder.Plant,
                site.Expansion, Vector2.DistanceSquared(unit.Position, point));
            if (best is { } current && rank.CompareTo(current) >= 0)
                return;

            best = rank;
            assignment = new Assignment(unit, site.Order, site.Position.Position,
                WorkPosition: approach.HasValue ? point : null);
        }
    }
}
