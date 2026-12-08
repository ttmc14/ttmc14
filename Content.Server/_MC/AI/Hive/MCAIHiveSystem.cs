using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Content.Server._MC.AI.Actions;
using Content.Shared._MC.AI;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly.Components;
using Content.Shared._MC.Xeno.Abilities.General.PlaceStructure;
using Content.Shared._MC.Xeno.Heal;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._RMC14.Xenonids;
using Content.Shared._RMC14.Xenonids.Construction;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._MC.AI.Hive;

public sealed partial class MCAIHiveSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly SharedMapSystem _maps = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hives = null!;
    [Dependency] private readonly MCXenoHealSystem _health = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;

    [Dependency] private readonly MCAIActionStockJellySystem _jelly = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;

    private const int SurveysPerTick = 8;
    private readonly Queue<EntityUid> _surveyQueue = new();
    private List<Unit> _units = [];
    private Dictionary<(EntityUid Hive, EntityUid Grid), BaseSurvey> _bases = [];
    private readonly HashSet<(EntityUid Hive, EntityUid Grid)> _surveyedBases = [];
    private readonly Queue<Assignment> _assignments = new();
    private TimeSpan _nextSurvey;
    private Task<(BaseLayout[] Layouts, List<Assignment> Orders)>? _job;

    private sealed record Unit(EntityUid Uid, EntityUid Hive, EntityUid Grid, Vector2 Position,
        bool Builder, bool Available, bool WellReady, IReadOnlySet<EntityCoordinates>? Excluded,
        EntProtoId Role, EntProtoId[] Choices, bool JellyReady, EntityCoordinates PreviousSite,
        bool BuildsWells, bool MakesJelly, Vector2i Tile);
    private readonly record struct Site(EntityCoordinates Position, MCAIHiveOrder Order,
        bool Expansion, Vector2? WorkPosition, Vector2? AlternatePosition, bool PreparesWell = false);
    private readonly record struct Assignment(Unit Unit, MCAIHiveOrder Order, Vector2 Destination,
        EntProtoId? Caste = null, Vector2? WorkPosition = null);

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCAIHiveMemberComponent, MCAIDestinationFailedEvent>(OnRouteFailed);
    }

    public override void Update(float frameTime)
    {
        if (_job is { IsCompleted: false })
            return;

        if (_job is not null)
        {
            var (layouts, orders) = _job.GetAwaiter().GetResult();
            foreach (var layout in layouts)
            {
                var survey = layout.Survey;
                if (TerminatingOrDeleted(survey.Grid) || TerminatingOrDeleted(survey.Hive) ||
                    !TryComp<MCAIHivePlanComponent>(survey.Hive, out var plan))
                    continue;

                foreach (var site in plan.Sites.Keys)
                {
                    if (site.EntityId == survey.Grid || TerminatingOrDeleted(site.EntityId))
                    {
                        plan.Sites.Remove(site);
                        plan.Pending.Remove(site);
                        plan.Obstructions.Remove(site);
                    }
                }

                foreach (var (site, order) in layout.Blueprint)
                {
                    plan.Sites.Add(site, order);
                }

                foreach (var site in layout.Jobs)
                {
                    plan.Pending.Add(site.Position, site.Order);
                }

                foreach (var (site, obstacle) in layout.Obstructions)
                {
                    plan.Obstructions.Add(site, obstacle);
                }
            }

            PublishSurvey();
            foreach (var assignment in orders)
            {
                _assignments.Enqueue(assignment);
            }

            _job = null;
        }

        for (var i = 0; i < SurveysPerTick && _assignments.TryDequeue(out var order); i++)
        {
            Apply(order);
        }

        if (_assignments.Count > 0)
            return;

        if (_surveyQueue.Count == 0)
        {
            if (_nextSurvey > _timing.CurTime)
                return;

            _nextSurvey = _timing.CurTime + TimeSpan.FromSeconds(1);
            var query = EntityQueryEnumerator<MCAIHiveMemberComponent, ActiveNPCComponent>();
            while (query.MoveNext(out var uid, out var member, out _))
            {
                if (member.Evolutions.Count > 0 || HasComp<XenoConstructionComponent>(uid))
                {
                    _surveyQueue.Enqueue(uid);
                }
            }

            _surveyedBases.Clear();
        }

        for (var i = 0; i < SurveysPerTick && _surveyQueue.TryDequeue(out var uid); i++)
        {
            Survey(uid);
        }

        if (_surveyQueue.Count != 0)
            return;

        if (_units.Count == 0)
        {
            PublishSurvey();
            return;
        }

        var units = _units;
        var bases = _bases;
        _units = [];
        _bases = [];
        var rosters = units.Any(unit => unit.Choices.Length > 0) ? GetRoster() : [];
        _job = Task.Run(() =>
        {
            var builders = units.Where(unit => unit.Builder).ToLookup(unit => (unit.Hive, unit.Grid));
            var layouts = bases.Values.Select(survey =>
            {
                var available = builders[(survey.Hive, survey.Grid)];
                return PlanBase(survey, available.Any(unit => unit.BuildsWells), available.Any(unit => unit.MakesJelly));
            }).ToArray();
            var orders = PlanOrders(units, layouts.ToDictionary(layout => (layout.Survey.Hive, layout.Survey.Grid)),
                rosters);
            return (layouts, orders);
        });
    }

    private void PublishSurvey()
    {
        var surveyed = new MCAIHiveSurveyedEvent(_surveyedBases);
        RaiseLocalEvent(ref surveyed);
    }

    private void Survey(EntityUid uid)
    {
        if (!TryComp<MCAIHiveMemberComponent>(uid, out var member) ||
            !TryComp<MCAIAgentComponent>(uid, out var agent) || !TryComp<XenoComponent>(uid, out var xeno) ||
            !HasComp<ActiveNPCComponent>(uid) || !_mobs.IsAlive(uid))
            return;

        var transform = Transform(uid);
        if (transform.GridUid is not { } grid)
            return;

        var builder = HasComp<XenoConstructionComponent>(uid);
        var hive = _hives.GetHive(uid)?.Owner ?? uid;
        var safe = !agent.Memory.StateHas("Threatened") && !agent.Memory.StateHas("Retreat");
        var recovering = agent.Memory.StateHas("Recover");
        var choices = safe && hive != uid && (!recovering || xeno.Tier == 0)
            ? GetEvolutionChoices(uid, member)
            : [];
        if (!builder && choices.Length == 0)
        {
            member.SuggestedCaste = null;
            return;
        }

        foreach (var (destination, retry) in member.FailedDestinations)
        {
            if (retry <= _timing.CurTime || destination.EntityId != grid)
            {
                member.FailedDestinations.Remove(destination);
            }
        }

        var position = _transform.WithEntityId(transform.Coordinates, grid).Position;
        var available = builder && safe && !recovering;
        var buildsWells = builder && HasComp<MCXenoPlaceStructureComponent>(uid);
        var makesJelly = builder && HasComp<MCXenoCreateResinJellyComponent>(uid);
        var tile = builder ? SurveyBase(uid, hive, grid, position) : default;
        var excluded = member.FailedDestinations.Count > 0 ? member.FailedDestinations.Keys.ToHashSet() : null;
        var wellReady = buildsWells && available && CanBuildWell(uid);
        _units.Add(new Unit(uid, hive, grid, position, builder, available, wellReady,
            excluded, xeno.Role.Id, choices, makesJelly && available && _jelly.CanStock(uid), member.Destination,
            buildsWells, makesJelly, tile));
    }

    internal EntityCoordinates? GetBaseCenter(EntityUid hive, EntityUid grid)
    {
        return TryComp<MCAIHivePlanComponent>(hive, out var plan) &&
               TryComp<MapGridComponent>(grid, out var gridComp) && plan.Centers.TryGetValue(grid, out var center)
            ? _maps.GridTileToLocal(grid, gridComp, center)
            : null;
    }

    internal bool TryGetOrder(EntityUid uid, MCAIHiveOrder order,
        [NotNullWhen(true)] out MCAIHiveMemberComponent? member)
    {
        if (!TryComp(uid, out member) || member.Order != order || member.Destination.EntityId != Transform(uid).GridUid)
            return false;

        RefreshGround((uid, member));
        return member.Order == order;
    }

    private void Apply(Assignment assignment)
    {
        var unit = assignment.Unit;
        if (!TryComp<MCAIHiveMemberComponent>(unit.Uid, out var member) || !HasComp<ActiveNPCComponent>(unit.Uid) ||
            TerminatingOrDeleted(unit.Grid) || Transform(unit.Uid).GridUid != unit.Grid ||
            (_hives.GetHive(unit.Uid)?.Owner ?? unit.Uid) != unit.Hive)
            return;

        var destination = new EntityCoordinates(unit.Grid, assignment.Destination);
        var work = assignment.WorkPosition is { } position ? new EntityCoordinates(unit.Grid, position) :
            (EntityCoordinates?) null;
        if (member.FailedDestinations.ContainsKey(destination) ||
            work is { } approach && member.FailedDestinations.ContainsKey(approach))
            return;

        SetOrder((unit.Uid, member), assignment.Order, destination, work);
        member.SuggestedCaste = assignment.Caste;
    }

    internal void SetOrder(Entity<MCAIHiveMemberComponent> entity, MCAIHiveOrder order, EntityCoordinates destination,
        EntityCoordinates? workPosition = null)
    {
        entity.Comp.Order = order;
        entity.Comp.Destination = destination;
        entity.Comp.WorkPosition = workPosition;
        RefreshGround(entity);
    }

    private void OnRouteFailed(Entity<MCAIHiveMemberComponent> entity, ref MCAIDestinationFailedEvent args)
    {
        var member = entity.Comp;
        if (member.Destination != args.Destination && member.WorkPosition != args.Destination)
            return;

        member.FailedDestinations[args.Destination] = _timing.CurTime + TimeSpan.FromSeconds(8);
        member.Order = MCAIHiveOrder.None;
    }
}
