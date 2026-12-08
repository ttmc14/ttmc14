using System.Linq;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Modules;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.NPC;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._MC.AI;

public sealed partial class MCAISystem : EntitySystem
{
    private const int MaxUpdates = 128;

    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly IGameTiming _timing = null!;

    [ViewVariables] private readonly List<EntityUid> _activeAgents = new(MaxUpdates);
    [ViewVariables] private readonly List<EntityUid> _toAdd = [];
    [ViewVariables] private readonly List<EntityUid> _toRemove = [];

    private int _nextAgent;
    private EntityQuery<MCAIAgentComponent> _query;

    public override void Initialize()
    {
        base.Initialize();

        _query = GetEntityQuery<MCAIAgentComponent>();

        SubscribeLocalEvent<MCAIAgentComponent, MapInitEvent>(OnAgentMapInit);
        SubscribeLocalEvent<MCAIAgentComponent, ComponentShutdown>(OnAgentShutdown);
        SubscribeLocalEvent<MCAIAgentComponent, MobStateChangedEvent>(OnAgentStateChanged);

        SubscribeLocalEvent<MCAIAgentComponent, PlayerAttachedEvent>(OnAgentPlayerAttach);
        SubscribeLocalEvent<MCAIAgentComponent, PlayerDetachedEvent>(OnAgentPlayerDetach);
        SubscribeLocalEvent<MCAIAgentComponent, MindControlAttemptEvent>(OnMindControlAttempt);
        SubscribeLocalEvent<MCAIAgentComponent, ExaminedEvent>(OnExamined);
    }

    public override void Update(float frameTime)
    {
        var count = Math.Min(MaxUpdates, _activeAgents.Count);
        for (var i = 0; i < count; i++)
        {
            _nextAgent %= _activeAgents.Count;
            var uid = _activeAgents[_nextAgent++];
            if (_query.TryComp(uid, out var component) && HasComp<ActiveNPCComponent>(uid))
                UpdateAgent((uid, component), frameTime);
        }

        foreach (var uid in _toRemove)
            _activeAgents.Remove(uid);

        _toRemove.Clear();

        // ReSharper disable once ForeachCanBePartlyConvertedToQueryUsingAnotherGetEnumerator
        foreach (var uid in _toAdd)
        {
            if (!_activeAgents.Contains(uid))
                _activeAgents.Add(uid);
        }

        _toAdd.Clear();
        UpdatePlanningJobs();
    }

    private void UpdateAgent(Entity<MCAIAgentComponent> entity, float frameTime)
    {
        UpdateMemory(entity);
        UpdateSensors(entity);
        if (HasComp<ActiveDoAfterComponent>(entity))
            return;

        UpdatePlaning(entity);
        UpdateActions(entity, frameTime);
    }

    private void UpdateMemory(Entity<MCAIAgentComponent> entity)
    {
        List<string>? removed = null;
        foreach (var (key, obj) in entity.Comp.Memory.Container)
        {
            if (obj is EntityUid entityUid)
            {
                if (TerminatingOrDeleted(entityUid))
                    (removed ??= []).Add(key);
            }
        }

        if (removed is not null)
            entity.Comp.Memory.ContainerRemove(removed);
    }

    private void UpdateSensors(Entity<MCAIAgentComponent> entity, bool force = false)
    {
        foreach (var sensor in entity.Comp.Sensors)
        {
            if (!CheckCondition(sensor))
                continue;

            sensor.UpdateNext = sensor.UpdateInterval + _timing.CurTime;
            SensorUpdate(entity, sensor);
        }

        if (entity.Comp.Memory.Revision == entity.Comp.PreviousMemoryRevision)
            return;

        entity.Comp.PreviousMemoryRevision = entity.Comp.Memory.Revision;
        foreach (var goal in entity.Comp.Goals)
        {
            if (!goal.InterruptsAction)
                continue;

            var active = entity.Comp.Memory.StateCheckPreconditions(goal.Preconditions);
            var plan = entity.Comp.Plan;
            if (active && !goal.WasActive &&
                (!plan.Has || goal.Priority > entity.Comp.Goals[plan.CurrentActiveGoalId].Priority))
            {
                ClearPlan(entity);
                CancelPendingActions(entity);
            }

            goal.WasActive = active;
        }

        Replan(entity, force: true);

        return;

        bool CheckCondition(MCAISensorInternal sensor)
        {
            if (force)
                return true;

            return sensor.UpdateNext <= _timing.CurTime &&
                   sensor.UpdateInterval > TimeSpan.Zero;
        }
    }

    private void CancelPendingActions(EntityUid uid)
    {
        if (!TryComp<DoAfterComponent>(uid, out var pending))
            return;

        foreach (var task in pending.DoAfters.Values.ToArray())
        {
            if (task.Args.User == uid && !task.Completed && !task.Cancelled)
            {
                _doAfter.Cancel(task.Id, pending);
            }
        }
    }

    private void UpdatePlaning(Entity<MCAIAgentComponent> entity)
    {
        if (entity.Comp.Plan.UpdateDelay > _timing.CurTime)
            return;

        entity.Comp.Plan.UpdateDelay = _timing.CurTime + entity.Comp.Plan.UpdateCooldown;
        Replan(entity);
    }

    private void UpdateActions(Entity<MCAIAgentComponent> entity, float frameTime)
    {
        if (!HasPlan(entity))
            return;

        if (entity.Comp.Plan.CurrentActionId >= entity.Comp.Plan.Size)
            return;

        ActionCurrentExecute(entity, frameTime);
    }
}
