using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Content.Server._MC.AI;
using Content.Shared._MC.AI;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly.Components;
using Content.Shared._MC.Xeno.Abilities.General.PlaceStructure;
using Content.Shared._MC.Xeno.Heal;
using Content.Shared._MC.Xeno.Hive.Planning;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._RMC14.Xenonids;
using Content.Shared._RMC14.Xenonids.Construction;
using Prometheus;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Content.Server._MC.Xeno.Hive.Planning;

public sealed partial class MCHivePlanningSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly IPrototypeManager _prototypes = null!;
    private static readonly ProtoId<MCHivePlanPrototype> DefaultStrategy = "MCHivePlanDefault";
    [Dependency] private readonly SharedMapSystem _maps = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hives = null!;
    [Dependency] private readonly MCXenoHealSystem _health = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;

    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;

    private static readonly TimeSpan SurveyBudget = TimeSpan.FromMilliseconds(0.5);
    private static readonly TimeSpan AssignmentBudget = TimeSpan.FromMilliseconds(0.5);
    private static readonly Gauge SurveyQueueSize = Metrics.CreateGauge(
        "mc_hive_ai_survey_queue", "Hive agents waiting for survey.");
    private static readonly Gauge AssignmentQueueSize = Metrics.CreateGauge(
        "mc_hive_ai_assignment_queue", "Hive assignments waiting to be applied.");
    private static readonly Histogram SurveyTime = Metrics.CreateHistogram(
        "mc_hive_ai_survey_seconds", "Time spent sampling hive terrain and agents.");
    private static readonly Histogram PrepareTime = Metrics.CreateHistogram(
        "mc_hive_ai_prepare_seconds", "Simulation time spent preparing hive planning jobs.");
    private static readonly Histogram ApplyTime = Metrics.CreateHistogram(
        "mc_hive_ai_apply_seconds", "Simulation time spent applying hive layouts and orders.");
    private static readonly Histogram PlanningTime = Metrics.CreateHistogram(
        "mc_hive_ai_planning_seconds", "Time spent planning a hive's orders.");
    private static readonly Counter RouteFailures = Metrics.CreateCounter(
        "mc_hive_ai_route_failures_total", "Hive work routes deferred after a navigation failure.");

    private readonly Queue<EntityUid> _assignmentQueue = new();
    private readonly Dictionary<EntityUid, Assignment> _assignments = [];
    private readonly Queue<EntityUid> _surveyQueue = new();
    private readonly List<Unit> _units = [];
    private readonly Dictionary<(EntityUid Hive, EntityUid Grid), BaseSurvey> _bases = [];
    private readonly HashSet<(EntityUid Hive, EntityUid Grid)> _surveyedBases = [];
    private readonly HashSet<(EntityUid Hive, EntityUid Grid)> _cycleBases = [];
    private TimeSpan _nextSurvey;
    private readonly Dictionary<EntityUid, Task<(BaseLayout[] Layouts, List<Assignment> Orders)>> _jobs = [];

    internal sealed record Unit(EntityUid Uid, EntityUid Hive, EntityUid Grid, Vector2 Position,
        bool Builder, bool Available, bool WellReady, IReadOnlySet<EntityCoordinates>? Excluded,
        EntProtoId Role, EntProtoId[] Choices, EntityCoordinates PreviousSite,
        bool BuildsWells, bool MakesJelly, Vector2i Tile, bool Raider, IReadOnlySet<EntityUid>? ExcludedTargets);
    internal readonly record struct Site(Vector2i Index, EntityCoordinates Position, MCHiveOrder Order,
        bool Expansion, Vector2i? WorkTile, Vector2i? AlternateTile, bool PreparesWell = false);
    internal readonly record struct Assignment(Unit Unit, MCHiveOrder Order, Vector2 Destination,
        EntProtoId? Caste = null, Vector2? WorkPosition = null, EntityUid? Miner = null,
        EntityCoordinates? Response = null);

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCHiveMemberComponent, MCAIDestinationFailedEvent>(OnRouteFailed);
    }

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        var applying = Stopwatch.GetTimestamp();
        if (ApplyFinishedJobs(applying))
        {
            PublishSurvey();
        }

        ApplyAssignments(applying);
        ApplyTime.Observe(Stopwatch.GetElapsedTime(applying).TotalSeconds);
        if (_walk is null && _surveyQueue.Count == 0)
        {
            if (_nextSurvey > _timing.CurTime)
                return;

            GatherSurveyAgents();
        }

        var start = Stopwatch.GetTimestamp();
        while (_walk is not null || _surveyQueue.Count > 0)
        {
            if (_walk is { } walk)
            {
                ContinueSurvey(walk);
            }
            else
            {
                Survey(_surveyQueue.Dequeue());
            }

            if (Stopwatch.GetElapsedTime(start) >= SurveyBudget)
            {
                break;
            }
        }

        if (_walk is null && _surveyQueue.Count == 0)
        {
            StartPlanningJobs();
        }

        SurveyTime.Observe(Stopwatch.GetElapsedTime(start).TotalSeconds);
        SurveyQueueSize.Set(_surveyQueue.Count + (_walk is null ? 0 : 1));
    }

    private void GatherSurveyAgents()
    {
        _nextSurvey = _timing.CurTime + TimeSpan.FromSeconds(1);
        var query = EntityQueryEnumerator<MCHiveMemberComponent, ActiveNPCComponent>();
        while (query.MoveNext(out var uid, out var member, out _))
        {
            if (member.Evolutions.Count > 0 || HasComp<XenoConstructionComponent>(uid) ||
                TryComp<XenoComponent>(uid, out var xeno) && xeno.Tier > 0)
            {
                _surveyQueue.Enqueue(uid);
            }
        }
    }

    private void ApplyAssignments(long start)
    {
        while (Stopwatch.GetElapsedTime(start) < AssignmentBudget && _assignmentQueue.TryDequeue(out var uid))
        {
            if (_assignments.Remove(uid, out var assignment))
            {
                Apply(assignment);
            }
        }

        AssignmentQueueSize.Set(_assignments.Count);
    }

    private bool ApplyFinishedJobs(long start)
    {
        var published = false;
        foreach (var (hive, job) in _jobs)
        {
            if (!job.IsCompleted)
                continue;

            _jobs.Remove(hive);
            if (job.IsFaulted || job.IsCanceled)
            {
                Log.Error($"Hive planning failed for {hive}: {job.Exception}");
                continue;
            }

            var (layouts, orders) = job.GetAwaiter().GetResult();
            foreach (var layout in layouts)
            {
                published |= ApplyLayout(layout);
            }

            foreach (var assignment in orders)
            {
                if (!_assignments.ContainsKey(assignment.Unit.Uid))
                {
                    _assignmentQueue.Enqueue(assignment.Unit.Uid);
                }

                _assignments[assignment.Unit.Uid] = assignment;
            }

            if (Stopwatch.GetElapsedTime(start) >= AssignmentBudget)
            {
                break;
            }
        }

        return published;
    }

    private bool ApplyLayout(BaseLayout layout)
    {
        var survey = layout.Survey;
        if (TerminatingOrDeleted(survey.Grid) || TerminatingOrDeleted(survey.Hive) ||
            !TryComp<MCHivePlanComponent>(survey.Hive, out var plan))
            return false;

        var changed = ReplaceGrid(plan.Sites, survey.Grid, layout.Blueprint);
        changed |= ReplaceGrid(plan.Pending, survey.Grid, layout.Pending);
        ReplaceGrid(plan.Obstructions, survey.Grid, layout.Obstructions);
        return changed;
    }

    private bool IsCurrent(Unit unit)
    {
        return !TerminatingOrDeleted(unit.Uid) && !TerminatingOrDeleted(unit.Grid) &&
               !TerminatingOrDeleted(unit.Hive) && HasComp<MapGridComponent>(unit.Grid) &&
               HasComp<ActiveNPCComponent>(unit.Uid) && HasComp<MCAIAgentComponent>(unit.Uid) &&
               HasComp<MCHiveMemberComponent>(unit.Uid) && _mobs.IsAlive(unit.Uid) &&
               Transform(unit.Uid).GridUid == unit.Grid && (_hives.GetHive(unit.Uid)?.Owner ?? unit.Uid) == unit.Hive;
    }

    internal void StartPlanningJobs()
    {
        var start = Stopwatch.GetTimestamp();
        // Agents and their grids can disappear between survey ticks.
        try
        {
            _units.RemoveAll(unit => !IsCurrent(unit));
            _cycleBases.Clear();
            foreach (var unit in _units)
            {
                if (unit.Builder)
                {
                    _cycleBases.Add((unit.Hive, unit.Grid));
                }
            }

            QueuePlanningJobs();
        }
        finally
        {
            _units.Clear();
            _bases.Clear();
            PrepareTime.Observe(Stopwatch.GetElapsedTime(start).TotalSeconds);
        }
    }

    private void QueuePlanningJobs()
    {
        var basesChanged = _surveyedBases.RemoveWhere(key => !_cycleBases.Contains(key) &&
            !_jobs.ContainsKey(key.Hive)) > 0;
        foreach (var key in _cycleBases)
        {
            basesChanged |= _surveyedBases.Add(key);
        }

        if (basesChanged)
        {
            PublishSurvey();
        }

        if (_units.Count == 0)
            return;

        var rosters = _units.Any(unit => unit.Choices.Length > 0) ? GetRoster() : [];
        var surveys = _bases.Values.Where(b => _cycleBases.Contains((b.Hive, b.Grid)))
            .ToLookup(survey => survey.Hive);
        foreach (var hive in _units.GroupBy(unit => unit.Hive))
        {
            if (_jobs.ContainsKey(hive.Key))
                continue;

            var units = hive.ToList();
            var bases = surveys[hive.Key].ToArray();
            var roster = rosters.GetValueOrDefault(hive.Key);
            var strategy = GetStrategy(hive.Key);
            var raid = SurveyRaid(units);
            _jobs[hive.Key] = Task.Run(() =>
            {
                var start = Stopwatch.GetTimestamp();
                var builders = units.Where(unit => unit.Builder).ToLookup(unit => unit.Grid);
                var layouts = new Dictionary<EntityUid, BaseLayout>(bases.Length);
                foreach (var survey in bases)
                {
                    var available = builders[survey.Grid];
                    layouts.Add(survey.Grid, PlanBase(survey, available.Any(unit => unit.BuildsWells),
                        available.Any(unit => unit.MakesJelly)));
                }

                var orders = PlanOrders(units, layouts, roster, strategy, raid);
                PlanningTime.Observe(Stopwatch.GetElapsedTime(start).TotalSeconds);
                return (layouts.Values.ToArray(), orders);
            });
        }

        var idle = !_units.Any(unit => unit.Available || unit.Raider || unit.Choices.Length > 0);
        if (_jobs.Count > 0 && idle)
        {
            // Idle plans can survey less often while no construction orders are pending.
            var working = EntityQueryEnumerator<MCHivePlanComponent>();
            while (working.MoveNext(out _, out var plan))
            {
                if (plan.Pending.Count > 0)
                    return;
            }

            _nextSurvey = _timing.CurTime + TimeSpan.FromSeconds(3);
        }
    }

    internal EntProtoId GetWellAction(EntityUid builder)
    {
        return GetStrategy(_hives.GetHive(builder)?.Owner ?? builder).WellAction;
    }

    internal EntProtoId GetBuildStructure(EntityUid builder, MCHiveOrder order, EntProtoId fallback)
    {
        var strategy = GetStrategy(_hives.GetHive(builder)?.Owner ?? builder);
        return order switch
        {
            MCHiveOrder.BuildWall => strategy.Wall,
            MCHiveOrder.BuildDoor => strategy.Door,
            _ => fallback,
        };
    }

    internal MCHivePlanPrototype GetStrategy(EntityUid hive)
    {
        return _prototypes.Index(TryComp<MCHivePlanComponent>(hive, out var plan)
            ? plan.Strategy
            : DefaultStrategy);
    }

    private bool ReplaceGrid<T>(Dictionary<EntityCoordinates, T> sites, EntityUid grid,
        Dictionary<EntityCoordinates, T> next)
    {
        var changed = false;
        foreach (var site in sites.Keys)
        {
            if (site.EntityId == grid ? !next.ContainsKey(site) : TerminatingOrDeleted(site.EntityId))
            {
                sites.Remove(site);
                changed = true;
            }
        }

        foreach (var (site, value) in next)
        {
            if (sites.TryGetValue(site, out var current) && EqualityComparer<T>.Default.Equals(value, current))
                continue;

            sites[site] = value;
            changed = true;
        }

        return changed;
    }

    private void PublishSurvey()
    {
        var surveyed = new MCHiveSurveyedEvent(_surveyedBases);
        RaiseLocalEvent(ref surveyed);
    }

    internal void Survey(EntityUid uid)
    {
        if (!TryComp<MCHiveMemberComponent>(uid, out var member) ||
            !TryComp<MCAIAgentComponent>(uid, out var agent) || !TryComp<XenoComponent>(uid, out var xeno) ||
            !HasComp<ActiveNPCComponent>(uid) || !_mobs.IsAlive(uid))
            return;

        var transform = Transform(uid);
        if (transform.GridUid is not { } grid || TerminatingOrDeleted(grid) || !HasComp<MapGridComponent>(grid))
            return;

        var builder = HasComp<XenoConstructionComponent>(uid);
        var hive = _hives.GetHive(uid)?.Owner ?? uid;
        if (TerminatingOrDeleted(hive))
            return;

        var safe = !agent.Memory.StateHas(MCAIFacts.Threatened) && !agent.Memory.StateHas(MCAIFacts.Retreat) &&
            !agent.Memory.StateHas(MCAIFacts.NearFire);
        var recovering = agent.Memory.StateHas(MCAIFacts.Recover);
        var choices = safe && hive != uid && (!recovering || xeno.Tier == 0)
            ? GetEvolutionChoices(uid, member)
            : [];
        var raider = member.CanRaid && !builder && xeno.Tier > 0 && safe && !recovering &&
            !agent.Memory.StateHas(MCAIFacts.Enemy) && !agent.Memory.StateHas(MCAIFacts.GrenadeDanger);
        if (!builder && choices.Length == 0 && !raider)
        {
            member.SuggestedCaste = null;
            return;
        }

        foreach (var (destination, retry) in member.FailedDestinations)
        {
            if (retry.ForgetAt <= _timing.CurTime || destination.EntityId != grid)
            {
                member.FailedDestinations.Remove(destination);
            }
        }

        var position = _transform.WithEntityId(transform.Coordinates, grid).Position;
        var available = builder && safe && !recovering;
        var buildsWells = builder && HasComp<MCXenoPlaceStructureComponent>(uid);
        var makesJelly = builder && HasComp<MCXenoCreateResinJellyComponent>(uid);
        var tile = builder ? SurveyBase(uid, hive, grid, position) : default;
        var excluded = member.FailedDestinations.Count > 0
            ? member.FailedDestinations.Where(pair => pair.Value.RetryAt > _timing.CurTime)
                .Select(pair => pair.Key).ToHashSet()
            : null;
        var previous = TryComp<MCHivePlanComponent>(hive, out var plan) &&
            plan.Reservations.TryGetValue(member.Destination, out var reservation) &&
            reservation.Builder == uid && reservation.Expires > _timing.CurTime
            ? member.Destination
            : EntityCoordinates.Invalid;
        var wellReady = buildsWells && available && CanBuildWell(uid, GetStrategy(hive));
        _units.Add(new Unit(uid, hive, grid, position, builder, available, wellReady,
            excluded, xeno.Role.Id, choices, previous,
            buildsWells, makesJelly, tile, raider, raider ? _ai.CopyUnreachableTargets(uid) : null));
    }

    internal EntityCoordinates? GetBaseCenter(EntityUid hive, EntityUid grid)
    {
        return TryComp<MCHivePlanComponent>(hive, out var plan) &&
               TryComp<MapGridComponent>(grid, out var gridComp) && plan.Centers.TryGetValue(grid, out var center)
            ? _maps.GridTileToLocal(grid, gridComp, center)
            : null;
    }

    internal bool TryGetOrder(EntityUid uid, MCHiveOrder order,
        [NotNullWhen(true)] out MCHiveMemberComponent? member)
    {
        if (!TryComp(uid, out member) || member.Order != order || member.Destination.EntityId != Transform(uid).GridUid)
            return false;

        RefreshGround((uid, member));
        return member.Order == order;
    }

    private void Apply(Assignment assignment)
    {
        var unit = assignment.Unit;
        if (!IsCurrent(unit) || !TryComp<MCHiveMemberComponent>(unit.Uid, out var member))
            return;

        ApplyRaidAssignment(assignment);

        var destination = new EntityCoordinates(unit.Grid, assignment.Destination);
        var work = assignment.WorkPosition is { } position ? new EntityCoordinates(unit.Grid, position) :
            (EntityCoordinates?) null;
        var now = _timing.CurTime;
        if (member.FailedDestinations.GetValueOrDefault(destination).RetryAt > now ||
            work is { } approach && member.FailedDestinations.GetValueOrDefault(approach).RetryAt > now)
            return;

        if (assignment.Order != MCHiveOrder.None && (!TryComp<MCAIAgentComponent>(unit.Uid, out var agent) ||
            !MCAISystem.AllowsWork(agent.Memory) || agent.Memory.StateHas(MCAIFacts.NearFire)))
            return;

        if (assignment.Order != MCHiveOrder.None && TryComp<MCHivePlanComponent>(unit.Hive, out var plan) &&
            plan.Reservations.TryGetValue(destination, out var reservation) && reservation.Builder != unit.Uid &&
            reservation.Expires > now && HasComp<ActiveNPCComponent>(reservation.Builder))
            return;

        if (assignment.Order != MCHiveOrder.None && TryComp<MapGridComponent>(unit.Grid, out var grid) &&
            (_fire.IsNearFire(unit.Uid, unit.Grid, _maps.TileIndicesFor(unit.Grid, grid, destination), 1) ||
             work is { } adjacent &&
             _fire.IsNearFire(unit.Uid, unit.Grid, _maps.TileIndicesFor(unit.Grid, grid, adjacent), 0)))
            return;

        SetOrder((unit.Uid, member), assignment.Order, destination, work);
        member.SuggestedCaste = assignment.Caste;
    }

    internal void SetOrder(Entity<MCHiveMemberComponent> entity, MCHiveOrder order, EntityCoordinates destination,
        EntityCoordinates? workPosition = null)
    {
        ClearWorkReservation(entity);
        entity.Comp.Order = order;
        entity.Comp.Destination = destination;
        entity.Comp.WorkPosition = workPosition;
        RefreshGround(entity);
        if (entity.Comp.Order != MCHiveOrder.None &&
            TryComp<MCHivePlanComponent>(_hives.GetHive(entity.Owner)?.Owner ?? entity.Owner, out var plan))
        {
            plan.Reservations[destination] = (entity.Owner, _timing.CurTime + TimeSpan.FromSeconds(5));
        }
    }

    private void ClearWorkReservation(Entity<MCHiveMemberComponent> entity)
    {
        var hive = _hives.GetHive(entity.Owner)?.Owner ?? entity.Owner;
        if (TryComp<MCHivePlanComponent>(hive, out var plan) &&
            plan.Reservations.TryGetValue(entity.Comp.Destination, out var reservation) &&
            reservation.Builder == entity.Owner)
        {
            plan.Reservations.Remove(entity.Comp.Destination);
        }
    }

    private void OnRouteFailed(Entity<MCHiveMemberComponent> entity, ref MCAIDestinationFailedEvent args)
    {
        var member = entity.Comp;
        if (member.Destination != args.Destination && member.WorkPosition != args.Destination)
            return;

        var previous = member.FailedDestinations.GetValueOrDefault(args.Destination);
        var attempts = Math.Min(previous.Attempts + 1, 8);
        var seconds = Math.Min(member.MaxRouteRetryDelay.TotalSeconds,
            member.RouteRetryDelay.TotalSeconds * (1 << (attempts - 1)));
        var retryAt = _timing.CurTime + TimeSpan.FromSeconds(seconds);
        member.FailedDestinations[args.Destination] =
            new MCHiveRouteFailure(attempts, retryAt, retryAt + member.MaxRouteRetryDelay);
        RouteFailures.Inc();
        ClearWorkReservation(entity);
        member.Order = MCHiveOrder.None;
        member.Destination = EntityCoordinates.Invalid;
        member.WorkPosition = null;
        _nextSurvey = TimeSpan.Zero;
    }
}
