using System.Numerics;
using Content.Shared._MC.Popup;
using Content.Shared._MC.Xeno.Abilities.Warlock.Shield.Components;
using Content.Shared.Coordinates;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Events;
using Robust.Shared.Spawners;

namespace Content.Shared._MC.Xeno.Abilities.Warlock.Shield;

public partial class MCSharedXenoShieldSystem
{
    [Dependency] private MCXenoDirectionalKnockbackSystem _directionalKnockback = null!;

    private void InitializeShield()
    {
        SubscribeLocalEvent<MCXenoShieldInstanceComponent, StartCollideEvent>(OnShieldStartCollide);
    }

    private void OnShieldStartCollide(Entity<MCXenoShieldInstanceComponent> entity, ref StartCollideEvent args)
    {
        if (TerminatingOrDeleted(entity) || entity.Comp.Terminating)
            return;

        if (TryComp<ProjectileComponent>(args.OtherEntity, out var projectile) &&
            DamageShield(entity, projectile.Damage.GetTotal().Float()))
            return;

        ShieldFreezeProjectile(entity, args.OtherEntity);
    }

    private bool DamageShield(Entity<MCXenoShieldInstanceComponent> entity, float damage)
    {
        entity.Comp.Integrity -= damage;
        DirtyField(entity, entity.Comp, nameof(MCXenoShieldInstanceComponent.Integrity));

        var percent = entity.Comp.Integrity / entity.Comp.IntegrityMax * 100f;
        var message = Loc.GetString("mc-xeno-psychic-shield-durability", ("percent", MathF.Round(percent, 1)));
        _popup.PopupEntServer(message, entity.Comp.OwnerUid, PopupType.MediumCaution);
        if (entity.Comp.Integrity > 0)
            return false;

        EndAbility(entity, forced: true);
        return true;
    }

    private void CreateShield(Entity<MCXenoShieldActiveComponent> entity, MCXenoShieldComponent config)
    {
        var shieldUid = PredictedSpawnAttachedTo(config.ShieldEntProtoId, entity.Owner.ToCoordinates().Offset(new Vector2(0, -1)));
        var shieldComponent = EnsureComp<MCXenoShieldInstanceComponent>(shieldUid);

        // Link shield to owner
        shieldComponent.OwnerUid = entity;
        DirtyField(shieldUid, shieldComponent, nameof(MCXenoShieldInstanceComponent.OwnerUid));

        // Link owner to shield
        entity.Comp.ShieldUid = shieldUid;
        DirtyField(entity, entity.Comp, nameof(MCXenoShieldActiveComponent.ShieldUid));
    }

    private void RemoveShield(Entity<MCXenoShieldActiveComponent> entity, bool reflect)
    {
        if (entity.Comp.ShieldUid is not { } shieldUid)
            return;

        entity.Comp.ShieldUid = null;
        DirtyField(entity, entity.Comp, nameof(MCXenoShieldActiveComponent.ShieldUid));

        if (!TryComp<MCXenoShieldInstanceComponent>(shieldUid, out var shieldInstanceComponent))
            return;

        shieldInstanceComponent.Terminating = true;
        DirtyField(shieldUid, shieldInstanceComponent, nameof(MCXenoShieldInstanceComponent.Terminating));

        var shieldDirection = _transform.GetWorldRotation(shieldUid).ToWorldVec();
        _directionalKnockback.Apply(entity, shieldDirection);

        var force = reflect ? -1f : 1f;
        ReleaseProjectiles((shieldUid, shieldInstanceComponent), force);
        ReleaseLasers((shieldUid, shieldInstanceComponent), reflect);

        _transform.SetParent(shieldUid, Transform(entity).ParentUid);

        var shieldTimedDespawn = EnsureComp<TimedDespawnComponent>(shieldUid);
        shieldTimedDespawn.Lifetime = 0.25f;

        _physics.SetBodyType(shieldUid, BodyType.Dynamic);
        _mcKnockback.Knockback(shieldUid, (Transform(shieldUid).LocalRotation - double.Pi / 2).ToVec() * -force, 5f, 30f);
    }
}
