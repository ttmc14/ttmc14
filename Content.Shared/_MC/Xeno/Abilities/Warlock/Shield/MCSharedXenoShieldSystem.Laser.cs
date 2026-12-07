using System.Numerics;
using Content.Shared._MC.Weapon.Laser.Components;
using Content.Shared._MC.Weapon.Laser.Events;
using Content.Shared._MC.Weapon.Laser.Systems;
using Content.Shared._MC.Xeno.Abilities.Warlock.Shield.Components;
using Content.Shared._RMC14.Projectiles;
using Content.Shared._RMC14.Weapons.Ranged.IFF;
using Content.Shared.Projectiles;
using Robust.Shared.Physics;
using Robust.Shared.Spawners;

namespace Content.Shared._MC.Xeno.Abilities.Warlock.Shield;

public partial class MCSharedXenoShieldSystem
{
    [Dependency] private readonly MCLaserProjectileSystem _lasers = null!;
    [Dependency] private readonly RMCProjectileSystem _rmcProjectiles = null!;

    private void InitializeLaser()
    {
        SubscribeLocalEvent<MCLaserTraceEvent>(OnLaserTrace);
        SubscribeLocalEvent<MCXenoShieldInstanceComponent, MCLaserImpactEvent>(OnLaserImpact);
    }

    private void OnLaserTrace(ref MCLaserTraceEvent args)
    {
        // The shield is a soft projectile sensor, so the normal hard-fixture raycast skips it.
        var shields = EntityQueryEnumerator<MCXenoShieldInstanceComponent, TransformComponent, FixturesComponent>();
        while (shields.MoveNext(out var uid, out var shield, out var xform, out var fixtures))
        {
            if (shield.Terminating || xform.MapID != args.Map)
                continue;

            var (_, _, inverse) = _transform.GetWorldPositionRotationInvMatrix(xform);
            var direction = Vector2.TransformNormal(args.Ray.Direction, inverse);
            if (direction.Y <= 0f)
                continue;

            var origin = Vector2.Transform(args.Ray.Position, inverse);
            foreach (var fixture in fixtures.Fixtures.Values)
            {
                var bounds = fixture.Shape.ComputeAABB(Robust.Shared.Physics.Transform.Empty, 0);
                var distance = (bounds.Bottom - origin.Y) / direction.Y;
                var x = origin.X + distance * direction.X;
                if (distance < 0f || distance > args.Length || x < bounds.Left || x > bounds.Right)
                    continue;

                var point = args.Ray.Position + distance * args.Ray.Direction;
                args.AddHit(new RayCastResults(distance, point, uid));
            }
        }
    }

    private void OnLaserImpact(Entity<MCXenoShieldInstanceComponent> shield, ref MCLaserImpactEvent args)
    {
        if (Net.IsClient || shield.Comp.Terminating || args.Captured)
            return;

        var beam = args.Projectile;
        args.Captured = true;
        _transform.SetParent(beam, shield.Owner);
        _transform.SetWorldRotationNoLerp(beam, args.Direction.ToAngle());
        RemComp<TimedDespawnComponent>(beam);
        RemComp<ProjectileIFFComponent>(beam);
        shield.Comp.CapturedLasers.Add(beam, args.RemainingRange);
        DamageShield(shield, Comp<ProjectileComponent>(beam).Damage.GetTotal().Float());
    }

    private void ReleaseLasers(Entity<MCXenoShieldInstanceComponent> shield, bool reflect)
    {
        var normal = _transform.GetWorldRotation(shield).RotateVec(-Vector2.UnitY);
        foreach (var (uid, remaining) in shield.Comp.CapturedLasers)
        {
            if (!TryComp<MCLaserProjectileComponent>(uid, out var laser))
                continue;

            var origin = _transform.GetMapCoordinates(uid);
            var direction = _transform.GetWorldRotation(uid).ToVec();
            if (reflect)
            {
                direction = Vector2.Reflect(direction, normal);
                ClaimProjectile(shield.Comp.OwnerUid, uid);
                _rmcProjectiles.ResetReflectedShot(uid, origin.Position);
            }

            _lasers.Fire((uid, laser), origin, direction, null, null, null, reflect ? null : remaining);
        }

        shield.Comp.CapturedLasers.Clear();
    }
}
