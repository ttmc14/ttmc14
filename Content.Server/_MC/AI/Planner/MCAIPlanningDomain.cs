using System.Linq;
using Content.Server._MC.AI.Planner.Objects;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Modules;

namespace Content.Server._MC.AI.Planner;

/// <summary>
/// Compiles an agent's GOAP rules into immutable masks and action lists shared by its planning requests.
/// </summary>
internal sealed class MCAIPlanningDomain
{
    private readonly Dictionary<string, MCAIState> _facts = [];

    internal readonly record struct Goal(int Index, MCAIState Mask, MCAIState Value, int[] Actions);

    public readonly ActionData[] Actions;
    public readonly Goal[] Goals;

    public MCAIPlanningDomain(IReadOnlyList<MCAIActionInternal> actions, IReadOnlyList<MCGoal> goals)
    {
        Actions = new ActionData[actions.Count];
        for (var i = 0; i < Actions.Length; i++)
        {
            var action = actions[i];
            var (conditions, required) = Encode(action.Preconditions);
            var (effects, values) = Encode(action.Effects);
            Actions[i] = new ActionData(conditions, required, effects, ~effects, values, action.Cost);
        }

        Goals = new Goal[goals.Count];
        var rank = 0;
        foreach (var i in Enumerable.Range(0, goals.Count).OrderByDescending(i => goals[i].Priority))
        {
            Encode(goals[i].Preconditions);
            var (mask, value) = Encode(goals[i].DesiredState);
            Goals[rank++] = new Goal(i, mask, value, RelevantActions(mask));
        }
    }

    /// <summary>
    /// Captures only the memory facts used by this domain.
    /// </summary>
    public MCAIState ReadState(MCAIMemory memory)
    {
        var state = default(MCAIState);
        foreach (var (key, bit) in _facts)
        {
            if (memory.StateHas(key))
            {
                state |= bit;
            }
        }

        return state;
    }

    private (MCAIState Mask, MCAIState Value) Encode(Dictionary<string, bool> facts)
    {
        var mask = default(MCAIState);
        var value = default(MCAIState);
        foreach (var (key, set) in facts)
        {
            if (!_facts.TryGetValue(key, out var bit))
            {
                bit = MCAIState.Bit(_facts.Count);
                _facts.Add(key, bit);
            }

            mask |= bit;
            if (set)
            {
                value |= bit;
            }
        }

        return (mask, value);
    }

    private int[] RelevantActions(MCAIState goal)
    {
        MCAIState previous;
        do
        {
            previous = goal;
            foreach (var action in Actions)
            {
                if ((action.Effects & goal) != default)
                {
                    goal |= action.Preconditions;
                }
            }
        } while (previous != goal);

        var relevant = new List<int>();
        for (var i = 0; i < Actions.Length; i++)
        {
            if ((Actions[i].Effects & goal) != default)
            {
                relevant.Add(i);
            }
        }

        return relevant.ToArray();
    }
}

internal enum MCAIActionAvailability : byte
{
    Unchecked,
    Unavailable,
    Available,
}
