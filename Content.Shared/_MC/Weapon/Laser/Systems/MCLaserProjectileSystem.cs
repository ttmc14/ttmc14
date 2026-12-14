using System.Linq;
using System.Numerics;
using Content.Shared._MC.Line;
using Content.Shared._MC.Weapon.Laser.Components;
using Content.Shared._MC.Weapon.Laser.Events;
using Content.Shared._RMC14.Projectiles;
using Content.Shared._RMC14.Weapons.Ranged.IFF;
using Content.Shared.Damage.Components;
using Content.Shared.Projectiles;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;

namespace Content.Shared._MC.Weapon.Laser.Systems;

/// <summary>
/// Resolves laser projectiles immediately after the weapon has applied its shot modifiers.
/// </summary>
public sealed class MCLaserProjectileSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly GunIFFSystem _iff = null!;
    [Dependency] private readonly MCLineSystem _line = null!;
    [Dependency] private readonly RMCProjectileSystem _rmcProjectiles = null!;
    [Dependency] private readonly SharedPhysicsSystem _physics = null!;
    [Dependency] private readonly SharedProjectileSystem _projectiles = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    /// <summary>
    /// Traces a prepared shot, draws its beam and applies the first eligible impact on the server.
    /// </summary>
    public void Fire(Entity<MCLaserProjectileComponent> beam, MapCoordinates origin, Vector2 direction,
        EntityUid? target, ICommonSession? shooterSession, ICommonSession? predictingSession, float? remainingRange = null)
    {
        var length = remainingRange ?? beam.Comp.MaxLength;
        if (_net.IsClient && predictingSession is null || direction.LengthSquared() <= 0f ||
            length <= 0f || MetaData(beam).EntityPrototype is not { } prototype)
        {
            QueueDel(beam);
            return;
        }

        var projectile = Comp<ProjectileComponent>(beam);
        var ray = new CollisionRay(origin.Position, Vector2.Normalize(direction), beam.Comp.CollisionMask);
        var hit = Trace((beam, projectile), origin.MapId, ray, length, target, shooterSession);
        var impact = new MapCoordinates(hit?.HitPos ?? origin.Position + ray.Direction * length, origin.MapId);
        _line.SpawnEffect(beam.Comp.EffectId, prototype.ID, origin, impact, predictingSession);
        if (_net.IsServer)
        {
            var fired = new MCLaserFiredEvent(origin, impact, ray.Direction, hit.HasValue);
            RaiseLocalEvent(beam, ref fired);
        }

        if (_net.IsClient || hit is not { } contact)
        {
            QueueDel(beam);
            return;
        }

        _transform.SetCoordinates(beam, _transform.ToCoordinates(Transform(beam).ParentUid, impact));
        var remaining = length - Vector2.Distance(origin.Position, impact.Position);
        var impactEvent = new MCLaserImpactEvent(beam, ray.Direction, remaining);
        RaiseLocalEvent(contact.HitEntity, ref impactEvent);
        if (impactEvent.Captured)
            return;

        QueueDel(beam);
        _projectiles.ProjectileCollide((beam, projectile, Comp<PhysicsComponent>(beam)), contact.HitEntity);
    }

    private RayCastResults? Trace(Entity<ProjectileComponent> beam, MapId map, CollisionRay ray,
        float length, EntityUid? target, ICommonSession? shooterSession)
    {
        var hits = _physics.IntersectRay(map, ray, length, beam.Comp.Shooter, false).ToList();
        var trace = new MCLaserTraceEvent(map, ray, length, shooterSession, hits);
        RaiseLocalEvent(beam, ref trace, broadcast: true);
        if (trace.NeedsSorting)
            hits.Sort(static (first, second) => first.Distance.CompareTo(second.Distance));

        foreach (var hit in hits.DistinctBy(hit => hit.HitEntity))
        {
            var uid = hit.HitEntity;
            if (uid == beam.Comp.Shooter || uid == beam.Comp.Weapon ||
                uid != target && CompOrNull<RequireProjectileTargetComponent>(uid)?.Active == true ||
                _iff.ShouldIgnoreProjectileHit(beam.Owner, uid) ||
                _rmcProjectiles.IsDodged(beam.Owner, uid, new MapCoordinates(hit.HitPos, map)))
                continue;

            var attempt = new MCLaserHitAttemptEvent(beam);
            RaiseLocalEvent(uid, ref attempt);
            if (attempt.Evaded)
                continue;

            return hit;
        }

        return null;
    }
}
