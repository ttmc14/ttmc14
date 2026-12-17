using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Weapon.Vali.Effects;

public sealed partial class MCWeaponReagentDamageMultipliedEffect : MCWeaponReagentEffect
{
    [DataField]
    public float Multiplier = 1f;

    [DataField]
    public bool IgnoreResistance = true;

    [DataField]
    public ProtoId<DamageTypePrototype>? DamageType;

    /// <inheritdoc />
    public override void Apply(EntityUid target, EntityUid user, FixedPoint2 damageAmount, DamageSpecifier damageSpecifier, EntityManager entityManager)
    {
        var damage = damageSpecifier * FixedPoint2.New(Multiplier);
        if (DamageType is { } type)
            damage = new DamageSpecifier { DamageDict = { [type.Id] = damage.GetTotal() } };

        entityManager.System<DamageableSystem>().TryChangeDamage(target, damage, IgnoreResistance, origin: user);
    }
}
