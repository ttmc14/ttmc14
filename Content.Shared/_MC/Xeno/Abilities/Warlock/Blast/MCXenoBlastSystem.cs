using System.Linq;
using Content.Shared._MC.Damage;
using Content.Shared._MC.Knockback;
using Content.Shared._MC.Line;
using Content.Shared._MC.Physics;
using Content.Shared._MC.StatusEffects.Stun;
using Content.Shared._MC.Stun;
using Content.Shared._MC.ZLevels.Weapons;
using Content.Shared.DoAfter;
using Content.Shared.Physics;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;

namespace Content.Shared._MC.Xeno.Abilities.Warlock.Blast;

public sealed class MCXenoBlastSystem : MCXenoAbilitySystem
{
    [Dependency] private readonly SharedAudioSystem _audio = null!;
    [Dependency] private readonly SharedPhysicsSystem _physics = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;

    [Dependency] private readonly MCKnockbackSystem _mcKnockback = null!;
    [Dependency] private readonly MCStunSystem _mcStun = null!;
    [Dependency] private readonly MCLineSystem _mcLine = null!;
    [Dependency] private readonly MCDamageableSystem _mcDamageable = null!;
    [Dependency] private readonly MCPhysicsFixtureCacheSystem _mcPhysicsFixtureCache = null!;
    [Dependency] private readonly MCZLevelShootingSystem _mcZLevelShooting = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCXenoBlastComponent, MCXenoBlastActionEvent>(OnAction);
        SubscribeLocalEvent<MCXenoBlastComponent, MCXenoBlastDoAfterEvent>(OnDoAfter);
    }

    private void OnAction(Entity<MCXenoBlastComponent> entity, ref MCXenoBlastActionEvent args)
    {
        if (args.Handled)
            return;

        if (!CanUseAction(entity, args.Action))
            return;

        if (!TryGetImpact(entity, args.Target, out var start, out var target))
            return;

        var doAfter = new DoAfterArgs(
            EntityManager,
            entity.Owner,
            entity.Comp.Delay,
            new MCXenoBlastDoAfterEvent(args.Action, start, target, EntityManager),
            entity.Owner)
        {
            BreakOnMove = true,
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

    /// <summary>
    /// Resolves the blast path for targeting and casting, including level changes and blocking fixtures.
    /// </summary>
    /// <returns>Whether the shot has a valid origin and a nonzero direction.</returns>
    public bool TryGetImpact(
        Entity<MCXenoBlastComponent> entity,
        EntityCoordinates aim,
        out MapCoordinates coordinatesStart,
        out MapCoordinates finalTarget)
    {
        finalTarget = default;
        if (!_mcZLevelShooting.TryGetAbilityShotCoordinates(entity, aim, out coordinatesStart,
                out var coordinatesTarget, entity.Comp.Range, projectDownward: true))
        {
            return false;
        }

        var direction = coordinatesTarget.Position - coordinatesStart.Position;
        var distance = direction.Length();

        if (distance <= 0)
            return false;

        var ray = new CollisionRay(
            coordinatesStart.Position,
            direction.Normalized(),
            (int) CollisionGroup.Opaque | (int) CollisionGroup.BarricadeImpassable
        );

        var results = _physics.IntersectRayWithPredicate(
            coordinatesStart.MapId,
            ray,
            distance,
            ent => ent == entity.Owner || IsDead(ent),
            false
        );

        finalTarget = coordinatesTarget;
        foreach (var result in results)
        {
            finalTarget = new MapCoordinates(result.HitPos, coordinatesTarget.MapId);
            break;
        }

        return true;
    }

    private void OnDoAfter(Entity<MCXenoBlastComponent> entity, ref MCXenoBlastDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        var action = GetEntity(args.ActionUid);
        if (!TryUseAction(entity, action))
            return;

        ActionStartUseDelay<MCXenoBlastActionEvent>(entity, action);

        args.Handled = true;

        Cast(entity, args.Start, args.Target);
    }

    private void Cast(Entity<MCXenoBlastComponent> entity, MapCoordinates startCoords, MapCoordinates targetCoords)
    {
        _audio.PlayPredicted(entity.Comp.EffectSound, _transform.ToCoordinates(targetCoords), entity);
        _mcLine.SpawnEffect(entity.Comp.RayEffectId, startCoords, targetCoords);

        ServerSpawn(entity.Comp.EffectId, targetCoords);

        var mapId = startCoords.MapId;

        var entities = _lookup.GetEntitiesInRange(targetCoords, entity.Comp.EffectRange, LookupFlags.Uncontained);

        foreach (var targetUid in entities)
        {
            if (!Targets.CanAreaAttackTarget(entity, targetUid))
                continue;

            // Ignore entities in storages etc.
            if (!IsOnMap(targetUid))
                continue;

            // Ignore god-mod entities
            if (!IsDamageable(targetUid))
                continue;

            // Ignore entities without collider
            var fixture = _mcPhysicsFixtureCache.GetFirstFixture(targetUid);
            if (fixture is null)
                continue;

            var coords = _transform.GetMapCoordinates(targetUid);
            var direction = coords.Position - targetCoords.Position;
            var distance = direction.Length();

            if (distance <= 0)
                continue;

            var ray = new CollisionRay(
                targetCoords.Position,
                direction.Normalized(),
                (int) CollisionGroup.Impassable
            );

            if (_physics.IntersectRayWithPredicate(mapId, ray, distance, Predicate).Any())
                continue;

            _mcDamageable.DealBombDamage(targetUid, entity.Comp.ArmorPiercing, entity.Comp.Damage,
                origin: entity, tool: entity);
            if (!Targets.IsVehicle(targetUid))
            {
                _mcStun.Slowdown(targetUid, entity.Comp.SlowdownDuration);
                _mcKnockback.Knockback(targetUid, direction, entity.Comp.KnockbackEntry);
            }

            RaiseEffect(entity, targetUid);
        }

        return;

        bool Predicate(EntityUid uid)
        {
            return Targets.IsMob(uid);
        }
    }
}
