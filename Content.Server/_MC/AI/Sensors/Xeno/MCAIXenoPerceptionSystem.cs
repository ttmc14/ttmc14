using System.Numerics;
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

    public override void Initialize()
    {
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

        EntityUid? closest = null;
        var best = float.MaxValue;
        foreach (var target in _factions.GetNearbyHostiles((entity.Owner, null, null), SightRange))
        {
            if (!TryComp(target, out TransformComponent? xform) || xform.GridUid != location.EntityId ||
                _mobs.IsDead(target) || HasComp<MCSentryComponent>(target) &&
                (!TryComp<MCDeployComponent>(target, out var deploy) || deploy.State != MCDeployState.Deployed))
                continue;

            if (!_interaction.InRangeUnobstructed(entity, new EntityCoordinates(target, 0, 0), SightRange,
                    CollisionGroup.Impassable, other => other == target))
                continue;

            var coordinates = _transform.WithEntityId(xform.Coordinates, location.EntityId);
            component.Contacts.Add(new MCAIXenoContact(target, coordinates));
            var distance = Vector2.DistanceSquared(location.Position, coordinates.Position);
            if (distance >= best)
                continue;

            best = distance;
            closest = target;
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

            shared.Sightings[(location.EntityId, Sector(location.Position))] =
                new MCAIXenoSighting(contact, entity, _timing.CurTime + TimeSpan.FromSeconds(0.8));
        }

        return component.Contacts;
    }

    internal MCAIXenoSighting? GetSharedContact(EntityUid agent, EntityCoordinates location)
    {
        if (_hive.GetHive(agent) is not { } hive || !TryComp(hive.Owner, out MCAIXenoSharedContactsComponent? shared))
            return null;

        var sector = Sector(location.Position);
        var distance = ShareRange * ShareRange;
        MCAIXenoSighting? best = null;
        for (var x = -1; x <= 1; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                var key = (location.EntityId, sector + new Vector2i(x, y));
                if (!shared.Sightings.TryGetValue(key, out var sighting) || sighting.Expires <= _timing.CurTime ||
                    sighting.Observer == agent || !HasComp<ActiveNPCComponent>(sighting.Observer) ||
                    !_hive.FromSameHive(agent, sighting.Observer) || TerminatingOrDeleted(sighting.Target) ||
                    _mobs.IsDead(sighting.Target) || !TryComp(sighting.Observer, out TransformComponent? observer) ||
                    observer.GridUid != location.EntityId)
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

    internal EntityCoordinates? GetDanger(Entity<MCAIXenoPerceptionComponent> entity, EntityUid grid)
    {
        return entity.Comp.DangerUntil > _timing.CurTime && entity.Comp.DangerPosition?.EntityId == grid
            ? entity.Comp.DangerPosition : null;
    }

    internal void RememberDanger(Entity<MCAIXenoPerceptionComponent> entity, EntityCoordinates danger)
    {
        entity.Comp.DangerPosition = danger;
        entity.Comp.DangerUntil = _timing.CurTime + TimeSpan.FromSeconds(5);
    }

    private void OnDamaged(Entity<MCAIXenoPerceptionComponent> entity, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || !HasComp<ActiveNPCComponent>(entity) || Transform(entity).GridUid is not { } grid)
            return;

        var source = args.Origin ?? args.Tool;
        if (source is not { } attacker || attacker == entity.Owner ||
            !TryComp(attacker, out TransformComponent? xform) || xform.GridUid != grid ||
            _factions.IsEntityFriendly(entity.Owner, attacker))
            return;

        entity.Comp.DangerPosition = _transform.WithEntityId(xform.Coordinates, grid);
        entity.Comp.DangerUntil = _timing.CurTime + TimeSpan.FromSeconds(8);
    }

    private static Vector2i Sector(Vector2 position)
    {
        return new Vector2i((int) MathF.Floor(position.X / ShareRange), (int) MathF.Floor(position.Y / ShareRange));
    }
}
