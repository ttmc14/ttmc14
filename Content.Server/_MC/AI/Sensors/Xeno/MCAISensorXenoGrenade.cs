using System.Numerics;
using Content.Server._MC.Xeno.Hive.Planning;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Explosion;
using Content.Shared._RMC14.Entrenching;
using Content.Shared.Explosion.Components;
using Content.Shared.Interaction;
using Content.Shared.Physics;
using Content.Shared.Tag;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._MC.AI.Sensors.Xeno;

public sealed partial class MCAISensorXenoGrenade : MCAISensor<MCAISensorXenoGrenade>
{
    [DataField(required: true)]
    public string DestinationKey = string.Empty;

    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.08);
}

public sealed class MCAISensorXenoGrenadeSystem : MCAISensorSystem<MCAISensorXenoGrenade>
{
    private static readonly ProtoId<TagPrototype> Grenade = "MCGrenade";
    private static readonly ProtoId<TagPrototype> TrainingGrenade = "MCGrenadeTraining";
    private const float BlastDistance = 8f;

    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly SharedMapSystem _maps = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly TagSystem _tags = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly MCHivePlanningSystem _planning = null!;

    private GameTick? _timersCheckedAt;
    private bool _hasTimedTriggers;

    private bool HasTimedTriggers()
    {
        if (_timersCheckedAt == _timing.CurTick)
            return _hasTimedTriggers;

        _timersCheckedAt = _timing.CurTick;
        var timers = EntityQueryEnumerator<ActiveTimerTriggerComponent>();
        _hasTimedTriggers = timers.MoveNext(out _, out _);
        return _hasTimedTriggers;
    }

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorXenoGrenade> args)
    {
        var transform = Transform(entity);
        var memory = entity.Comp.Memory;
        var key = args.Sensor.DestinationKey;
        if (!HasTimedTriggers() || transform.GridUid is not { } gridUid ||
            !TryComp<MapGridComponent>(gridUid, out var grid))
        {
            memory.ContainerRemove<EntityCoordinates>(key);
            return false;
        }

        var start = _transform.WithEntityId(transform.Coordinates, gridUid);
        var grenades = new List<EntityCoordinates>();
        foreach (var grenade in _lookup.GetEntitiesInRange<ActiveTimerTriggerComponent>(start, BlastDistance + 2f,
                     LookupFlags.Uncontained))
        {
            if (Transform(grenade).MapID != transform.MapID || _tags.HasTag(grenade.Owner, TrainingGrenade) ||
                !(_tags.HasTag(grenade.Owner, Grenade) || HasComp<MCExplosiveComponent>(grenade) ||
                  HasComp<ExplosiveComponent>(grenade)))
                continue;

            var site = _transform.WithEntityId(Transform(grenade).Coordinates, gridUid);
            grenades.Add(site);
            _planning.ReportHazard(entity, site, TimeSpan.FromSeconds(3));
        }

        if (grenades.Count == 0)
        {
            memory.ContainerRemove<EntityCoordinates>(key);
            return false;
        }

        var best = Score(start);
        if (best >= BlastDistance && !memory.StateHas(args.Sensor.ConditionKey))
        {
            memory.ContainerRemove<EntityCoordinates>(key);
            return false;
        }

        var destination = start;
        if (best < BlastDistance)
        {
            if (memory.ContainerTryGet<EntityCoordinates>(key, out var previous) && previous.EntityId == gridUid &&
                !Ai.RecentlyUnreachable(entity, previous) && Ai.InReach(entity, previous, 0f))
            {
                Consider(previous, 0.2f);
            }

            var nearest = Vector2.Zero;
            var distance = float.MaxValue;
            foreach (var grenade in grenades)
            {
                var offset = grenade.Position - start.Position;
                if (offset.LengthSquared() >= distance)
                    continue;

                nearest = offset;
                distance = offset.LengthSquared();
            }

            for (var i = 0; i < 12; i++)
            {
                var direction = new Angle(i * Math.Tau / 12).ToVec();
                if (Vector2.Dot(direction, nearest) > 0.05f)
                    continue;

                for (var step = 1; step <= BlastDistance; step++)
                {
                    var sample = new EntityCoordinates(gridUid, start.Position + direction * step);
                    var index = _maps.TileIndicesFor(gridUid, grid, sample);
                    var site = _maps.GridTileToLocal(gridUid, grid, index);
                    if (_maps.GetTileRef(gridUid, grid, index).Tile.IsEmpty || !Ai.InReach(entity, site, 0f))
                    {
                        break;
                    }

                    if (!Ai.RecentlyUnreachable(entity, site))
                    {
                        Consider(site);
                    }
                }
            }
        }

        memory.ContainerSet(key, destination);
        return true;

        void Consider(EntityCoordinates site, float bonus = 0f)
        {
            var score = Score(site) - 0.025f * Vector2.Distance(start.Position, site.Position) + bonus;
            if (score <= best)
                return;

            best = score;
            destination = site;
        }

        float Score(EntityCoordinates site)
        {
            var point = _transform.ToMapCoordinates(site);
            var safety = BlastDistance + 1f;
            foreach (var grenade in grenades)
            {
                var distance = Vector2.Distance(grenade.Position, site.Position);
                if (distance < BlastDistance &&
                    _interaction.InRangeUnobstructed(_transform.ToMapCoordinates(grenade), point, 0f,
                        CollisionGroup.Impassable | CollisionGroup.InteractImpassable,
                        uid => HasComp<BarricadeComponent>(uid)))
                {
                    safety = Math.Min(safety, distance);
                }
            }

            return safety;
        }
    }
}
