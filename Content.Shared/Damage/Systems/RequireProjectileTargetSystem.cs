using Content.Shared._MC.Weapons.Range.Cover;
using Content.Shared.Projectiles;
using Content.Shared.Standing;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Containers;
using Robust.Shared.Physics.Events;

namespace Content.Shared.Damage.Components;

public sealed class RequireProjectileTargetSystem : EntitySystem
{
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly MCProjectileCoverSystem _projectileCover = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<RequireProjectileTargetComponent, PreventCollideEvent>(PreventCollide);
        SubscribeLocalEvent<RequireProjectileTargetComponent, StoodEvent>(StandingBulletHit);
        SubscribeLocalEvent<RequireProjectileTargetComponent, DownedEvent>(LayingBulletPass);
    }

    private void PreventCollide(Entity<RequireProjectileTargetComponent> ent, ref PreventCollideEvent args)
    {
        var other = args.OtherEntity;
        if (args.Cancelled || !ent.Comp.Active || !TryComp<ProjectileComponent>(other, out var projectile))
            return;

        var targeted = CompOrNull<TargetedProjectileComponent>(other)?.Target == ent.Owner;
        if (ent.Comp.UntargetedHitChance is { } chance)
        {
            if (!args.OurFixture.Hard || projectile.Weapon == ent.Owner)
            {
                args.Cancelled = true;
                return;
            }

            if (!targeted)
                args.Cancelled = !_projectileCover.HitsCover(ent, other, chance);

            return;
        }

        // Let shooters hit the container they are firing from. Some projectiles no longer have a shooter.
        if (targeted || projectile.Shooter is not { } shooter || TerminatingOrDeleted(shooter))
            return;

        if (!_container.IsEntityOrParentInContainer(shooter))
            args.Cancelled = true;
    }

    private void SetActive(Entity<RequireProjectileTargetComponent> ent, bool value)
    {
        if (ent.Comp.Active == value)
            return;

        ent.Comp.Active = value;
        Dirty(ent);
    }

    private void StandingBulletHit(Entity<RequireProjectileTargetComponent> ent, ref StoodEvent args)
    {
        SetActive(ent, false);
    }

    private void LayingBulletPass(Entity<RequireProjectileTargetComponent> ent, ref DownedEvent args)
    {
        SetActive(ent, true);
    }
}
