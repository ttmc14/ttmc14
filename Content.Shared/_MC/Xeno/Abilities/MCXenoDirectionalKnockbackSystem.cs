using System.Numerics;
using Content.Shared._MC.Utilities.Math;
using Content.Shared.Item;
using Content.Shared.Throwing;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Systems;

namespace Content.Shared._MC.Xeno.Abilities;

public sealed class MCXenoDirectionalKnockbackSystem : EntitySystem
{
    public const float DefaultSpeed = 15f;

    [Dependency] private MCXenoAbilityTargetSystem _targets = null!;
    [Dependency] private EntityLookupSystem _lookup = null!;
    [Dependency] private SharedTransformSystem _transform = null!;
    [Dependency] private SharedPhysicsSystem _physics = null!;
    [Dependency] private ThrowingSystem _throwing = null!;

    /// <summary>
    /// Throws enemies and loose items in the closest cardinal direction from the source.
    /// </summary>
    /// <param name="source">The entity emitting the knockback.</param>
    /// <param name="direction">The direction of the knockback in map coordinates.</param>
    /// <param name="speed">The throw speed.</param>
    /// <param name="onContact">Called for each movable entity in the area with its knockback eligibility.</param>
    public void Apply(
        EntityUid source,
        Vector2 direction,
        float speed = DefaultSpeed,
        Action<EntityUid, bool>? onContact = null)
    {
        var origin = _transform.GetMapCoordinates(source);
        direction = direction.CardinalDirection();
        var center = origin.Position + direction * 2;
        var entities = _lookup.GetEntitiesIntersecting(origin.MapId, Box2.CenteredAround(center, new Vector2(2)));
        _lookup.GetEntitiesIntersecting(origin.MapId, Box2.UnitCentered.Translated(origin.Position), entities);
        var throwOffset = direction * 6;

        foreach (var uid in entities)
        {
            if (source == uid)
                continue;

            var transform = Transform(uid);
            if (transform.Anchored || !HasComp<MapGridComponent>(transform.ParentUid))
                continue;

            var canKnockback = _targets.CanTarget(source, uid) ||
                HasComp<ItemComponent>(uid) && _targets.IsEnemy(source, uid);
            onContact?.Invoke(uid, canKnockback);
            if (!canKnockback)
                continue;

            _physics.SetLinearVelocity(uid, Vector2.Zero);
            _throwing.TryThrow(uid, throwOffset, baseThrowSpeed: speed);
        }
    }
}
