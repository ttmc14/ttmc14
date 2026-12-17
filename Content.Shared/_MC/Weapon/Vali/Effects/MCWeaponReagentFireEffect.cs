using Content.Shared._MC.Flammable;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;

namespace Content.Shared._MC.Weapon.Vali.Effects;

public sealed partial class MCWeaponReagentFireEffect : MCWeaponReagentEffect
{
    [DataField]
    public int Intensity = 30;

    [DataField]
    public int Duration = 5;

    /// <inheritdoc />
    public override void Apply(EntityUid target, EntityUid user, FixedPoint2 damageAmount, DamageSpecifier damageSpecifier, EntityManager entityManager)
    {
        entityManager.System<MCSharedFlammableSystem>().AdjustFireStacks(target, Intensity, Duration, Duration, ignite: true);
    }
}
