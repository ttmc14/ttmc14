using System.Numerics;
using Content.Server._MC.Xeno.Hive.Planning;
using Content.Shared._MC.Engineering.Deploy.Components;
using Content.Shared._MC.Engineering.Sentries.Components;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared.Damage;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC;
using Content.Shared.NPC.Systems;
using Content.Shared.Physics;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Server._MC.AI.Sensors.Xeno;

public sealed class MCAIXenoPerceptionSystem : EntitySystem
{
    private const float SightRange = 14f;
    private const float ShareRange = 10f;

    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly NpcFactionSystem _factions = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly MCHivePlanningSystem _planning = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCAIXenoPerceptionComponent, DamageChangedEvent>(OnDamaged);
    }

    internal IReadOnlyList<MCAIXenoContact> Observe(Entity<MCAIXenoPerceptionComponent> entity,
        EntityCoordinates location)
    {
        var component = entity.Comp;
        if (component.Grid == location.EntityId && component.ObserveAfter > _timing.CurTime)
            return component.Contacts;

        component.Grid = location.EntityId;
        component.ObserveAfter = _timing.CurTime + TimeSpan.FromSeconds(0.32);
        component.Contacts.Clear();

        var world = _transform.ToMapCoordinates(location);
        MCAIXenoContact? closest = null;
        var best = float.MaxValue;
        foreach (var target in _factions.GetNearbyHostiles((entity.Owner, null, null), SightRange))
        {
            if (!TryComp(target, out TransformComponent? xform) || xform.MapID != world.MapId ||
                _mobs.IsDead(target) || !IsActiveContact(target))
                continue;

            if (!_interaction.InRangeUnobstructed(entity, new EntityCoordinates(target, 0, 0), SightRange,
                    CollisionGroup.Impassable, other => other == target))
                continue;

            var coordinates = _transform.WithEntityId(xform.Coordinates, location.EntityId);
            var stationary = HasComp<MCSentryComponent>(target);
            if (stationary)
            {
                _planning.ReportHazard(entity, coordinates, TimeSpan.FromSeconds(4));
            }

            component.Contacts.Add(new MCAIXenoContact(target, coordinates, stationary));
            var distance = Vector2.DistanceSquared(location.Position, coordinates.Position);
            if (distance >= best)
                continue;

            best = distance;
            closest = new MCAIXenoContact(target, coordinates, stationary);
        }

        var groupSize = 0;
        if (closest is { } leader)
        {
            foreach (var nearby in component.Contacts)
            {
                if (!nearby.Stationary &&
                    Vector2.DistanceSquared(leader.Coordinates.Position, nearby.Coordinates.Position) <= 36f)
                {
                    groupSize++;
                }
            }
        }

        _planning.ReportObservation(entity, location, closest?.Coordinates, groupSize);
        if (closest is { } seen)
        {
            RememberDanger(entity, seen.Coordinates, seen.Target);
        }

        if (closest is { } contact && _hive.GetHive(entity.Owner) is { } hive)
        {
            var shared = EnsureComp<MCAIXenoSharedContactsComponent>(hive.Owner);
            if (shared.NextPrune <= _timing.CurTime)
            {
                foreach (var (key, sighting) in shared.Sightings)
                {
                    if (sighting.Expires <= _timing.CurTime)
                    {
                        shared.Sightings.Remove(key);
                    }
                }

                shared.NextPrune = _timing.CurTime + TimeSpan.FromSeconds(4);
            }

            shared.Sightings[(world.MapId, Sector(world.Position))] =
                new MCAIXenoSighting(contact.Target, entity, _timing.CurTime + TimeSpan.FromSeconds(0.8));
        }

        return component.Contacts;
    }

    internal MCAIXenoSighting? GetSharedContact(EntityUid agent, EntityCoordinates location)
    {
        if (_hive.GetHive(agent) is not { } hive || !TryComp(hive.Owner, out MCAIXenoSharedContactsComponent? shared))
            return null;

        var world = _transform.ToMapCoordinates(location);
        var sector = Sector(world.Position);
        var distance = ShareRange * ShareRange;
        MCAIXenoSighting? best = null;
        for (var x = -1; x <= 1; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                var key = (world.MapId, sector + new Vector2i(x, y));
                if (!shared.Sightings.TryGetValue(key, out var sighting) || sighting.Expires <= _timing.CurTime ||
                    sighting.Observer == agent || !HasComp<ActiveNPCComponent>(sighting.Observer) ||
                    !_hive.FromSameHive(agent, sighting.Observer) || TerminatingOrDeleted(sighting.Target) ||
                    _mobs.IsDead(sighting.Target) || !TryComp(sighting.Observer, out TransformComponent? observer) ||
                    observer.MapID != world.MapId || Transform(sighting.Target).MapID != world.MapId ||
                    !IsActiveContact(sighting.Target))
                    continue;

                var reporter = _transform.WithEntityId(observer.Coordinates, location.EntityId);
                var squared = Vector2.DistanceSquared(reporter.Position, location.Position);
                if (squared > distance)
                    continue;

                distance = squared;
                best = sighting;
            }
        }

        return best;
    }

    internal EntityCoordinates? GetRetreatDanger(Entity<MCAIXenoPerceptionComponent> entity,
        EntityCoordinates location)
    {
        var remembered = GetDanger(entity, location.EntityId);
        if (remembered is not null || GetSharedContact(entity, location) is not { } shared)
            return remembered;

        return _transform.WithEntityId(Transform(shared.Target).Coordinates, location.EntityId);
    }

    private EntityCoordinates? GetDanger(Entity<MCAIXenoPerceptionComponent> entity, EntityUid grid)
    {
        var component = entity.Comp;
        if (component.DangerUntil <= _timing.CurTime || component.DangerPosition is not { } position ||
            position.EntityId != grid || component.DangerSource is { } uid &&
            (TerminatingOrDeleted(uid) || _mobs.IsDead(uid) || !IsActiveContact(uid) ||
             Transform(uid).MapID != Transform(grid).MapID))
            return null;

        var elapsed = Math.Min(1f, (float) (_timing.CurTime - component.DangerSeenAt).TotalSeconds);
        return new EntityCoordinates(grid, position.Position + component.DangerVelocity * elapsed);
    }

    internal void RememberDanger(Entity<MCAIXenoPerceptionComponent> entity, EntityCoordinates danger, EntityUid source)
    {
        var component = entity.Comp;
        var now = _timing.CurTime;
        var elapsed = (float) (now - component.DangerSeenAt).TotalSeconds;
        component.DangerVelocity = component.DangerSource == source && elapsed > 0f && elapsed < 1f &&
            component.DangerPosition is { } previous && previous.EntityId == danger.EntityId
            ? Vector2.Clamp((danger.Position - previous.Position) / elapsed, new Vector2(-6f), new Vector2(6f))
            : Vector2.Zero;
        component.DangerPosition = danger;
        component.DangerSource = source;
        component.DangerSeenAt = now;
        component.DangerUntil = now + TimeSpan.FromSeconds(18);
    }

    private void OnDamaged(Entity<MCAIXenoPerceptionComponent> entity, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || !HasComp<ActiveNPCComponent>(entity) || Transform(entity).GridUid is not { } grid)
            return;

        var source = args.Origin ?? args.Tool;
        if (source is not { } attacker || attacker == entity.Owner ||
            !TryComp(attacker, out TransformComponent? xform) || xform.MapID != Transform(entity).MapID ||
            _factions.IsEntityFriendly(entity.Owner, attacker))
            return;

        RememberDanger(entity, _transform.WithEntityId(xform.Coordinates, grid), attacker);
    }

    internal bool IsActiveContact(EntityUid target)
    {
        return !HasComp<MCSentryComponent>(target) ||
               TryComp<MCDeployComponent>(target, out var deploy) && deploy.State == MCDeployState.Deployed &&
               (!TryComp<MCSentryRoundsComponent>(target, out var rounds) || rounds.Rounds > 0);
    }

    private static Vector2i Sector(Vector2 position)
    {
        return new Vector2i((int) MathF.Floor(position.X / ShareRange), (int) MathF.Floor(position.Y / ShareRange));
    }
}
