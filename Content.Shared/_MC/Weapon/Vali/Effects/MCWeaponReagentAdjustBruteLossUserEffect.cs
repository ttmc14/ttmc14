using Content.Shared._MC.Damage;
using Content.Shared._MC.Mob.Stamina;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;

namespace Content.Shared._MC.Weapon.Vali.Effects;

public sealed partial class MCWeaponReagentAdjustBruteLossUserEffect : MCWeaponReagentEffect
{
    [DataField]
    public float Amount;

    [DataField]
    public float StaminaRecovery;

    /// <inheritdoc />
    public override void Apply(EntityUid target, EntityUid user, FixedPoint2 damageAmount, DamageSpecifier damageSpecifier, EntityManager entityManager)
    {
        entityManager.System<MCDamageableSystem>().AdjustBruteLoss(user, Amount);
        entityManager.System<MCStaminaSystem>().ApplyDamage(user, -StaminaRecovery);
    }
}
