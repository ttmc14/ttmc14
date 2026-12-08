using System.Numerics;
using Content.Server._MC.AI.Planner.Objects;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Modules;

namespace Content.Server._MC.AI.Planner;

/// <summary>
/// Searches a snapshot of an agent's facts and available actions. Each worker reuses its own search buffers.
/// </summary>
public sealed partial class MCAIPlanner
{
    private readonly List<Node> _nodes = [];
    private readonly PriorityQueue<int, (float Cost, int Order)> _open = new();
    private readonly Dictionary<BigInteger, float> _bestCost = new();

    internal (int Goal, int[] Actions) Solve(MCAIPlanningDomain domain, BigInteger start,
        List<int> goals, MCAIActionAvailability[] available, int maxIterations = 256)
    {
        foreach (var rank in goals)
        {
            var goal = domain.Goals[rank];
            var path = Search(domain.Actions, goal, start, available, maxIterations);
            if (path is { Length: > 0 })
                return (goal.Index, path);
        }

        return (-1, []);
    }

    /// <summary>
    /// Finds a least-cost plan for a single goal within the search budget.
    /// </summary>
    public static bool Plan(MCAIMemory memory, Dictionary<string, bool> goalState,
        List<MCAIActionInternal> availableActions, List<MCAIActionInternal> resultPlan, int maxIterations = 256)
    {
        var domain = new MCAIPlanningDomain(availableActions, [new MCGoal { DesiredState = goalState }]);
        if (new MCAIPlanner().Search(domain.Actions, domain.Goals[0], domain.ReadState(memory), null, maxIterations)
            is not { } path)
            return false;

        resultPlan.Clear();
        foreach (var index in path)
        {
            resultPlan.Add(availableActions[index]);
        }

        return true;
    }

    private int[]? Search(ActionData[] actions, MCAIPlanningDomain.Goal goal, BigInteger start,
        MCAIActionAvailability[]? available, int maxIterations)
    {
        _nodes.Clear();
        _open.Clear();
        _bestCost.Clear();
        Enqueue(start, -1, -1, 0f);

        while (_open.TryDequeue(out var index, out _) && maxIterations > 0)
        {
            var node = _nodes[index];
            if (node.Cost > _bestCost[node.State])
                continue;

            if ((node.State & goal.Mask) == goal.Value)
                return ReconstructPlan(index);

            maxIterations--;
            foreach (var actionIndex in goal.Actions)
            {
                if (available is not null && available[actionIndex] != MCAIActionAvailability.Available)
                    continue;

                var action = actions[actionIndex];
                if ((node.State & action.Preconditions) != action.Required)
                    continue;

                var next = (node.State & action.Preserved) | action.Values;
                var cost = node.Cost + action.Cost;
                if (_bestCost.TryGetValue(next, out var best) && best <= cost)
                    continue;

                Enqueue(next, actionIndex, index, cost);
            }
        }

        return null;
    }
}
