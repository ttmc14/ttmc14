using Content.Server._MC.AI.Planner.Objects;

namespace Content.Server._MC.AI.Planner;

public sealed partial class MCAIPlanner
{
    private void Enqueue(MCAIState state, int action, int parent, float cost, float estimate)
    {
        var index = _nodes.Count;
        _nodes.Add(new Node(state, parent, action, cost));
        _open.Enqueue(index, (cost + estimate, index));
        _bestCost[state] = cost;
    }

    private int[] ReconstructPlan(int index)
    {
        var actions = new List<int>();
        while (_nodes[index].Parent >= 0)
        {
            var node = _nodes[index];
            actions.Add(node.Action);
            index = node.Parent;
        }

        actions.Reverse();
        return actions.ToArray();
    }
}
