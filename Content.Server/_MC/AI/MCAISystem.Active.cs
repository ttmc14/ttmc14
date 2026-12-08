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

        _requestedPlans.Remove(entity.Owner);
        ClearPlan((entity.Owner, entity.Comp));
        RemComp<ActiveNPCComponent>(entity);
        AgentActiveListRemove(entity);
    }

    private void AgentActiveListAdd(EntityUid uid)
    {
        _toRemove.Remove(uid);
        if (!_activeAgents.Contains(uid) && !_toAdd.Contains(uid))
            _toAdd.Add(uid);
    }

    private void AgentActiveListRemove(EntityUid uid)
    {
        _toAdd.Remove(uid);
        if (_activeAgents.Contains(uid) && !_toRemove.Contains(uid))
            _toRemove.Add(uid);
    }
}
