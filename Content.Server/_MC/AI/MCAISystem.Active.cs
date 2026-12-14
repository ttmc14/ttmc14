using Content.Shared._MC.AI;
using Content.Shared.NPC;
using JetBrains.Annotations;
using Robust.Shared.Player;

namespace Content.Server._MC.AI;

public sealed partial class MCAISystem
{
    /// <summary>
    /// Enables the agent and schedules its first update.
    /// </summary>
    [PublicAPI]
    public void AgentWake(Entity<MCAIAgentComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp, false) || TerminatingOrDeleted(entity) ||
            _mobState.IsIncapacitated(entity) || HasComp<ActorComponent>(entity) ||
            !HasComp<MCAIPlanningComponent>(entity))
            return;

        EnsureComp<ActiveNPCComponent>(entity);
        AgentActiveListAdd(entity);
        UpdateSensors((entity.Owner, entity.Comp), force: true);
    }

    /// <summary>
    /// Stops active actions and discards outstanding planning requests.
    /// </summary>
    [PublicAPI]
    public void AgentSleep(Entity<MCAIAgentComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp, false))
            return;

        if (TryComp<MCAIPlanningComponent>(entity, out var planning))
        {
            planning.LastUpdated = null;
            planning.LastObservedState = null;
        }

        _requestedPlans.Remove(entity.Owner);
        ClearPlan((entity.Owner, entity.Comp));
        RemComp<ActiveNPCComponent>(entity);
        AgentActiveListRemove(entity);
    }

    private void AgentActiveListAdd(EntityUid uid)
    {
        _toRemove.Remove(uid);
        if (!_activeIndices.ContainsKey(uid))
        {
            _toAdd.Add(uid);
        }
    }

    private void AgentActiveListRemove(EntityUid uid)
    {
        _toAdd.Remove(uid);
        _toRemove.Add(uid);
    }

    private void RemoveActiveAgent(EntityUid uid)
    {
        if (!_activeIndices.Remove(uid, out var index))
            return;

        var lastIndex = _activeAgents.Count - 1;
        if (index != lastIndex)
        {
            var last = _activeAgents[lastIndex];
            _activeAgents[index] = last;
            _activeIndices[last] = index;
        }

        _activeAgents.RemoveAt(lastIndex);
    }
}
