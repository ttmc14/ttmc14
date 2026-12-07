using System.Numerics;
using Content.Server.Movement.Components;
using Content.Server.Movement.Systems;
using Content.Shared._MC.Weapon.Laser.Components;
using Content.Shared._MC.Weapon.Laser.Events;
using Content.Shared._RMC14.Movement;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Timing;

namespace Content.Server._MC.Weapons.Laser;

/// <summary>
/// Rechecks nearby moving fixtures at their buffered position for the shooter's last observed tick.
/// </summary>
public sealed class MCLaserLagCompensationSystem : EntitySystem
{
    // Bound the broadphase search and keep teleports from dragging a hitbox across the map.
    private const float MaxRewindDistance = 8f;

    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly LagCompensationSystem _lag = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly SharedRMCLagCompensationSystem _history = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        SubscribeLocalEvent<MCLaserProjectileComponent, MCLaserTraceEvent>(OnTrace);
    }

    private void OnTrace(Entity<MCLaserProjectileComponent> beam, ref MCLaserTraceEvent args)
    {
        if (args.Session is not { } session)
            return;

        var observed = _history.GetLastRealTick(session.UserId);
        if (observed >= _timing.CurTick)
            return;

        var age = (_timing.CurTick.Value - observed.Value) * _timing.TickPeriod;
        if (age > _lag.BufferTime)
            return;

        var shotTime = _timing.CurTime - age;
        var ray = args.Ray;
        var end = ray.Position + ray.Direction * args.Length;
        var bounds = new Box2(Vector2.Min(ray.Position, end), Vector2.Max(ray.Position, end));
        var candidates = new HashSet<Entity<LagCompensationComponent>>();
        _lookup.GetEntitiesIntersecting(args.Map, bounds.Enlarged(MaxRewindDistance), candidates,
            LookupFlags.Dynamic | LookupFlags.Approximate);

        foreach (var (uid, history) in candidates)
        {
            if (uid == session.AttachedEntity ||
                !TryComp<PhysicsComponent>(uid, out var body) || !body.CanCollide || body.BodyType == BodyType.Static ||
                (body.CollisionLayer & ray.CollisionMask) == 0 || !TryComp<FixturesComponent>(uid, out var fixtures))
                continue;

            var xform = Transform(uid);
            if (!_lag.TryGetPreviousPose((uid, history), shotTime, out var coordinates, out var angle) ||
                coordinates.EntityId != xform.ParentUid ||
                coordinates == xform.Coordinates && angle == xform.LocalRotation ||
                Vector2.DistanceSquared(coordinates.Position, xform.LocalPosition) >
                MaxRewindDistance * MaxRewindDistance)
                continue;

            var historical = _transform.ToMapCoordinates(coordinates);
            if (historical.MapId != args.Map)
                continue;

            var pose = new Transform(historical.Position, angle + _transform.GetWorldRotation(xform.ParentUid));
            args.RemoveHits(uid);
            if (GetNearestHit(uid, fixtures, pose, ray, args.Length) is { } hit)
                args.AddHit(hit);
        }
    }

    private static RayCastResults? GetNearestHit(EntityUid uid, FixturesComponent fixtures, Transform pose,
        CollisionRay ray, float distance)
    {
        RayCastResults? nearest = null;
        foreach (var fixture in fixtures.Fixtures.Values)
        {
            if (!fixture.Hard || (fixture.CollisionLayer & ray.CollisionMask) == 0)
                continue;

            for (var i = 0; i < fixture.Shape.ChildCount; i++)
            {
                var box = fixture.Shape.ComputeAABB(pose, i);
                if (!ray.Intersects(box, out var entry, out var point) || entry > distance)
                    continue;

                distance = entry;
                nearest = new RayCastResults(entry, point, uid);
            }
        }

        return nearest;
    }
}
