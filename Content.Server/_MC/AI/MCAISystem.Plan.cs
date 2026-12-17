using System.Threading.Tasks;
using Content.Server._MC.AI.Planner;
using Content.Shared._MC.AI;
using Content.Shared.NPC;
using Prometheus;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Content.Server._MC.AI;

public sealed partial class MCAISystem
{
    private const int PlanBatchSize = 16;
    private static readonly Gauge PlanQueueSize = Metrics.CreateGauge(
        "mc_ai_plan_queue", "MCAI requests waiting for a planning batch.");
    private static readonly Histogram SolveTime = Metrics.CreateHistogram(
        "mc_ai_planning_seconds", "Time spent solving an MCAI planning batch.");
    private static readonly Counter StalePlans = Metrics.CreateCounter(
        "mc_ai_stale_plans_total", "MCAI planning results dropped after relevant facts changed.");
    private readonly Queue<PlanTicket> _planQueue = new();
    private readonly Dictionary<EntityUid, PlanTicket> _requestedPlans = new();
    private Task<(int Goal, int[] Actions)[]>? _planJob;
    private readonly List<PlanTicket> _batch = new(PlanBatchSize);
    private readonly MCAIPlanner _solver = new();

    private sealed class PlanTicket(EntityUid agent)
    {
        public readonly EntityUid Agent = agent;
        public MCAIState State;
        public MCAIPlanningDomain? Domain;
    }

    private readonly record struct PlanSnapshot(MCAIPlanningDomain Domain, MCAIState State,
        List<int> Goals, MCAIActionAvailability[] Actions);

    private static bool HasPlan(Entity<MCAIAgentComponent> entity) => entity.Comp.Plan.Has;

    private void Replan(Entity<MCAIAgentComponent> entity, bool force = false)
    {
        var plan = entity.Comp.Plan;
        if ((plan.Has && !force) || _doAfter.GetRunningDoAfter(entity) is not null)
            return;

        if (plan.Has && !entity.Comp.Memory.StateCheckPreconditions(
                entity.Comp.Goals[plan.CurrentActiveGoalId].Preconditions))
        {
            ClearPlan(entity);
        }

        var uid = entity.Owner;
        if (_requestedPlans.ContainsKey(uid))
            return;

        var ticket = new PlanTicket(uid);
        _requestedPlans.Add(uid, ticket);
        _planQueue.Enqueue(ticket);
    }

    private void UpdatePlanningJobs()
    {
        PlanQueueSize.Set(_planQueue.Count);
        if (_planJob is { IsCompleted: false })
            return;

        if (_planJob is not null)
        {
            var job = _planJob;
            _planJob = null;
            try
            {
                if (job.IsFaulted || job.IsCanceled)
                {
                    Log.Error($"MCAI planning failed: {job.Exception}");
                    foreach (var ticket in _batch)
                    {
                        if (_requestedPlans.GetValueOrDefault(ticket.Agent) != ticket)
                            continue;

                        _requestedPlans.Remove(ticket.Agent);
                        if (_query.TryComp(ticket.Agent, out var agent))
                        {
                            Replan((ticket.Agent, agent), force: true);
                        }
                    }
                }
                else
                {
                    var results = job.GetAwaiter().GetResult();
                    for (var i = 0; i < _batch.Count; i++)
                    {
                        ApplyResult(_batch[i], results[i]);
                    }
                }
            }
            finally
            {
                foreach (var ticket in _batch)
                {
                    if (_requestedPlans.GetValueOrDefault(ticket.Agent) == ticket)
                    {
                        _requestedPlans.Remove(ticket.Agent);
                    }
                }

                _batch.Clear();
            }
        }

        List<PlanSnapshot>? snapshots = null;
        for (var i = 0; i < PlanBatchSize && _planQueue.TryDequeue(out var ticket); i++)
        {
            if (!_requestedPlans.TryGetValue(ticket.Agent, out var current) || current != ticket)
                continue;

            if (!_query.TryComp(ticket.Agent, out var component) ||
                !TryComp<MCAIPlanningComponent>(ticket.Agent, out var planning) ||
                !HasComp<ActiveNPCComponent>(ticket.Agent) || _doAfter.GetRunningDoAfter(ticket.Agent) is not null)
            {
                _requestedPlans.Remove(ticket.Agent);
                continue;
            }

            var memory = component.Memory;
            var domain = planning.Domain;
            List<int>? goals = null;
            MCAIActionAvailability[]? available = null;
            for (var rank = 0; rank < domain.Goals.Length; rank++)
            {
                var compiled = domain.Goals[rank];
                var goal = component.Goals[compiled.Index];
                if (!memory.StateCheckPreconditions(goal.Preconditions) ||
                    memory.StateCheckPreconditions(goal.DesiredState))
                    continue;

                var actions = available ??= new MCAIActionAvailability[domain.Actions.Length];
                foreach (var index in compiled.Actions)
                {
                    if (actions[index] != MCAIActionAvailability.Unchecked)
                        continue;

                    actions[index] = ActionExecutable((ticket.Agent, component), component.Actions[index])
                        ? MCAIActionAvailability.Available : MCAIActionAvailability.Unavailable;
                }

                (goals ??= []).Add(rank);
            }

            ticket.State = domain.ReadState(memory);
            ticket.Domain = domain;
            if (goals is null || available is null)
            {
                ApplyResult(ticket, (-1, []));
                continue;
            }

            (snapshots ??= new List<PlanSnapshot>(PlanBatchSize)).Add(
                new PlanSnapshot(domain, ticket.State, goals, available));
            _batch.Add(ticket);
        }

        if (snapshots is not null)
        {
            _planJob = Task.Run(() => SolveBatch(snapshots));
        }
    }

    private (int Goal, int[] Actions)[] SolveBatch(List<PlanSnapshot> snapshots)
    {
        var start = Stopwatch.GetTimestamp();
        var results = new (int Goal, int[] Actions)[snapshots.Count];
        for (var i = 0; i < snapshots.Count; i++)
        {
            var snapshot = snapshots[i];
            results[i] = _solver.Solve(snapshot.Domain, snapshot.State, snapshot.Goals, snapshot.Actions);
        }

        SolveTime.Observe(Stopwatch.GetElapsedTime(start).TotalSeconds);
        return results;
    }

    private void ApplyResult(PlanTicket ticket, (int Goal, int[] Actions) result)
    {
        var uid = ticket.Agent;
        if (!_requestedPlans.TryGetValue(uid, out var current) || current != ticket)
            return;

        _requestedPlans.Remove(uid);
        if (!_query.TryComp(uid, out var component) || !HasComp<ActiveNPCComponent>(uid) ||
            _doAfter.GetRunningDoAfter(uid) is not null)
            return;

        if (!TryComp<MCAIPlanningComponent>(uid, out var planning))
            return;

        if (ticket.Domain != planning.Domain || ticket.State != planning.Domain.ReadState(component.Memory))
        {
            StalePlans.Inc();
            Replan((uid, component), force: true);
            return;
        }

        if (result.Goal < 0 || result.Actions.Length == 0)
        {
            ClearPlan((uid, component));
            return;
        }

        if (!component.Memory.StateCheckPreconditions(component.Goals[result.Goal].Preconditions) ||
            !ActionExecutable((uid, component), component.Actions[result.Actions[0]]))
        {
            Replan((uid, component), force: true);
            return;
        }

        var plan = component.Plan;

        if (plan.Has && plan.CurrentActiveGoalId == result.Goal &&
            plan.CurrentAction == component.Actions[result.Actions[0]])
        {
            plan.Current.Clear();
        }
        else
        {
            ClearPlan((uid, component));
        }

        foreach (var index in result.Actions)
        {
            plan.Current.Add(component.Actions[index]);
        }

        plan.CurrentActionId = 0;
        plan.CurrentActiveGoalId = result.Goal;
    }

    private void ClearPlan(Entity<MCAIAgentComponent> entity)
    {
        ActionCurrentShutdown(entity);

        entity.Comp.Plan.Clear();
    }
}
