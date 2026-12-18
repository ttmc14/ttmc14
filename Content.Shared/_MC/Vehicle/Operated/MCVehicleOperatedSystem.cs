using Content.Shared._MC.Vehicle.Operated.Components;
using Content.Shared._MC.Weapon.Laser.Events;
using Content.Shared.ActionBlocker;
using Content.Shared.Movement.Systems;
using Content.Shared.Projectiles;
using Robust.Shared.Physics.Events;

namespace Content.Shared._MC.Vehicle.Operated;

public sealed partial class MCVehicleOperatedSystem : EntitySystem
{
    [Dependency] private readonly SharedMoverController _mover = null!;
    [Dependency] private readonly ActionBlockerSystem _actionBlocker = null!;

    public override void Initialize()
    {
        InitializeEnter();
        InitializeOperator();

        SubscribeLocalEvent<MCVehicleOperatedComponent, PreventCollideEvent>(OnPreventCollide);
        SubscribeLocalEvent<MCVehicleOperatedComponent, MCLaserHitAttemptEvent>(OnLaserHitAttempt);
    }

    /// <summary>
    /// Checks whether the specified entity is the current operator of the vehicle.
    /// </summary>
    public bool IsOperatedBy(EntityUid vehicle, EntityUid? operatorUid) =>
        operatorUid is not null && TryComp<MCVehicleOperatedComponent>(vehicle, out var operated) &&
        operated.Operator == operatorUid;

    private void OnLaserHitAttempt(Entity<MCVehicleOperatedComponent> entity, ref MCLaserHitAttemptEvent args)
    {
        if (TryComp<ProjectileComponent>(args.Projectile, out var projectile) &&
            projectile.Shooter is { } shooter && shooter == entity.Comp.Operator)
            args.Evaded = true;
    }

    private void OnPreventCollide(Entity<MCVehicleOperatedComponent> entity, ref PreventCollideEvent args)
    {
        if (!TryComp<ProjectileComponent>(args.OtherEntity, out var projectileComponent))
            return;

        if (projectileComponent.Shooter is not { } shooter || shooter != entity.Comp.Operator)
            return;

        args.Cancelled = true;
    }
}
