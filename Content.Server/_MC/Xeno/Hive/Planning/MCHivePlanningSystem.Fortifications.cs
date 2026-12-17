using System.Linq;

namespace Content.Server._MC.Xeno.Hive.Planning;

public sealed partial class MCHivePlanningSystem
{
    private readonly record struct Fortification(Vector2i[] Tiles, Vector2i? Entrance, Vector2i Normal);
    private static readonly Vector2i[] FortificationAxes = [new(1, 0), new(0, 1)];
    private static readonly Vector2i[] CoreWalls = [new(-1, 1), new(1, -1)];
    private const int BayWidth = 4;
    private const int CaveCrossingWidth = 6;

    private static IEnumerable<Fortification> GetFortifications(BaseSurvey survey)
    {
        var tiles = survey.Tiles;
        var passages = new HashSet<Vector2i>();
        foreach (var crossing in GetCaveCrossings(survey, passages))
        {
            yield return crossing;
        }

        var junctions = new HashSet<Vector2i>();
        foreach (var normal in FortificationAxes)
        {
            var tangent = new Vector2i(normal.Y, normal.X);
            var sections = new Dictionary<Vector2i, List<int>>();
            foreach (var (index, tile) in tiles)
            {
                var delta = index - survey.Center;
                var depth = delta.X * normal.X + delta.Y * normal.Y;
                if (Math.Abs(depth) % BayWidth != BayWidth / 2 || passages.Contains(index) ||
                    !CanFortify(tile) || !HasThroughPassage(tiles, index, normal))
                    continue;

                var along = delta.X * tangent.X + delta.Y * tangent.Y;
                var offset = along % BayWidth;
                if (Math.Abs(offset) == BayWidth / 2)
                    continue;

                if (Math.Abs(offset) > BayWidth / 2)
                {
                    offset -= Math.Sign(offset) * BayWidth;
                }

                var middle = index - tangent * offset;
                if (!sections.TryGetValue(middle, out var offsets))
                {
                    offsets = [];
                    sections.Add(middle, offsets);
                }

                offsets.Add(offset);
            }

            foreach (var (middle, offsets) in sections)
            {
                offsets.Sort();
                for (var i = 0; i < offsets.Count;)
                {
                    var start = i++;
                    while (i < offsets.Count && offsets[i] == offsets[i - 1] + 1)
                    {
                        i++;
                    }

                    var run = offsets.GetRange(start, i - start).Select(n => middle + tangent * n).ToArray();
                    if ((middle - survey.Center).LengthSquared > 9 && !run.Any(IsColonized))
                        continue;

                    if (run.Length == 1 && !Directions.Any(dir => tiles.GetValueOrDefault(run[0] + dir).Support))
                        continue;

                    // On east-west partitions the entrance adjoins the junction. Builders can
                    // still reach the last corner after the other branches have become solid.
                    var entrance = normal.Y == 1 ? middle + tangent * (BayWidth / 2 - 1) : middle;
                    var door = run.OrderBy(index => tiles[index].Built == MCHiveOrder.BuildWall)
                        .ThenByDescending(index => tiles[index].Built == MCHiveOrder.BuildDoor)
                        .ThenBy(index => (index - entrance).LengthSquared).First();
                    yield return new Fortification(run,
                        tiles[door].Built == MCHiveOrder.BuildWall ? null : door, normal);
                    if (offsets[start] == 1 - BayWidth / 2)
                    {
                        junctions.Add(run[0] - tangent);
                    }

                    if (offsets[i - 1] == BayWidth / 2 - 1)
                    {
                        junctions.Add(run[^1] + tangent);
                    }
                }
            }
        }

        foreach (var index in junctions)
        {
            if (!CanFortify(tiles.GetValueOrDefault(index)) || passages.Contains(index))
                continue;

            var normal = FortificationAxes.FirstOrDefault(axis =>
                tiles.GetValueOrDefault(index - axis).Reachable || tiles.GetValueOrDefault(index + axis).Reachable);
            if (normal != Vector2i.Zero)
            {
                yield return new Fortification([index], null, normal);
            }
        }

        // Cover the sides of the core while keeping its four direct approaches and the well sites free.
        foreach (var offset in CoreWalls)
        {
            var index = survey.Center + offset;
            if (CanFortify(tiles.GetValueOrDefault(index)) && !passages.Contains(index) &&
                FortificationAxes.All(axis => HasThroughPassage(tiles, index, axis)))
            {
                yield return new Fortification([index], null, new Vector2i(0, 1));
            }
        }

        bool IsColonized(Vector2i index) => tiles[index].Weeds ||
            tiles[index].Built is MCHiveOrder.BuildDoor or MCHiveOrder.BuildWall;
    }

    private static bool CanFortify(BaseTile tile) => tile.Obstacle is not null ||
        tile.CanBuild && (tile.Weeds || tile.CanPlant) ||
        tile.Built is MCHiveOrder.BuildDoor or MCHiveOrder.BuildWall;

    private static bool HasThroughPassage(Dictionary<Vector2i, BaseTile> tiles, Vector2i index, Vector2i normal) =>
        tiles.GetValueOrDefault(index - normal).Reachable && tiles.GetValueOrDefault(index + normal).Reachable;

    private static IEnumerable<Fortification> GetCaveCrossings(BaseSurvey survey, HashSet<Vector2i> passages)
    {
        var tiles = survey.Tiles;
        var candidates = new List<Fortification>();
        foreach (var (rock, edge) in tiles)
        {
            if (!IsRock(edge))
                continue;

            foreach (var normal in FortificationAxes)
            {
                var tangent = new Vector2i(normal.Y, normal.X);
                var start = rock + tangent;
                var end = start;
                while ((end - rock).LengthSquared < CaveCrossingWidth * CaveCrossingWidth &&
                       CanFortify(tiles.GetValueOrDefault(end)))
                {
                    end += tangent;
                }

                if (end == start || !IsRock(tiles.GetValueOrDefault(end)))
                    continue;

                var run = new List<Vector2i>();
                for (var index = start; index != end; index += tangent)
                {
                    run.Add(index);
                }

                // Never cut across the silo's work area or plan an isolated gate far outside the hive.
                if (run.Any(index => (index - survey.Center).LengthSquared < 4) ||
                    !run.Any(index => tiles[index].Weeds || tiles[index].Built != MCHiveOrder.None ||
                        (index - survey.Center).LengthSquared <= 16 ||
                        Directions.Any(dir => tiles.GetValueOrDefault(index + dir).Weeds)))
                    continue;

                var middle = run[run.Count / 2];
                var door = run.Where(index => HasThroughPassage(tiles, index, normal) &&
                        tiles[index].Built != MCHiveOrder.BuildWall)
                    .OrderByDescending(index => tiles[index].Built == MCHiveOrder.BuildDoor)
                    .ThenBy(index => (index - middle).LengthSquared)
                    .Select(index => (Vector2i?) index).FirstOrDefault();
                if (door is null || run.Any(index => !tiles.GetValueOrDefault(index - normal).Reachable &&
                        !tiles.GetValueOrDefault(index + normal).Reachable && tiles[index].Built == MCHiveOrder.None))
                    continue;

                passages.UnionWith(run);
                candidates.Add(new Fortification(run.ToArray(), door, normal));
            }
        }

        var nearby = new HashSet<Vector2i>();
        foreach (var crossing in candidates.OrderByDescending(c => c.Tiles.Any(index =>
                     tiles[index].Built is MCHiveOrder.BuildWall or MCHiveOrder.BuildDoor))
                     .ThenBy(c => c.Tiles.Length)
                     .ThenByDescending(AlignsWithBay)
                     .ThenByDescending(c => c.Tiles.Count(index => tiles[index].Weeds))
                     .ThenBy(c => (c.Entrance!.Value - survey.Center).LengthSquared)
                     .ThenBy(c => c.Entrance!.Value.X).ThenBy(c => c.Entrance!.Value.Y))
        {
            if (crossing.Tiles.Any(nearby.Contains))
                continue;

            var entrance = crossing.Entrance!.Value;
            passages.Add(entrance - crossing.Normal);
            passages.Add(entrance + crossing.Normal);
            yield return crossing;
            // Distance along the passage keeps two separate tunnels on opposite sides of rock independent.
            var visited = crossing.Tiles.ToHashSet();
            var queue = new Queue<(Vector2i Index, int Steps)>(crossing.Tiles.Select(index => (index, 0)));
            while (queue.TryDequeue(out var cell))
            {
                nearby.Add(cell.Index);
                if (cell.Steps >= CaveCrossingWidth - 1)
                    continue;

                foreach (var dir in Directions)
                {
                    var next = cell.Index + dir;
                    if (tiles.GetValueOrDefault(next).Reachable && visited.Add(next))
                    {
                        queue.Enqueue((next, cell.Steps + 1));
                    }
                }
            }
        }

        static bool IsRock(BaseTile tile) => tile is { Reachable: false, Support: true, Built: MCHiveOrder.None };

        bool AlignsWithBay(Fortification crossing)
        {
            var delta = crossing.Tiles[0] - survey.Center;
            var depth = delta.X * crossing.Normal.X + delta.Y * crossing.Normal.Y;
            return Math.Abs(depth) % CaveCrossingWidth == CaveCrossingWidth / 2;
        }
    }
}
