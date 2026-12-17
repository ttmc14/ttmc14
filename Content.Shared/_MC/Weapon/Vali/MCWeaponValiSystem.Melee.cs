using Content.Shared._MC.Weapon.Vali.Components;
using Content.Shared._MC.Weapon.Vali.Events;
using Content.Shared.Mobs.Components;
using Content.Shared.Weapons.Melee.Events;

namespace Content.Shared._MC.Weapon.Vali;

public sealed partial class MCWeaponValiSystem
{
    private void InitializeMelee()
    {
        SubscribeLocalEvent<MCWeaponValiComponent, MeleeHitEvent>(OnMeleeHit);
    }

    private void OnMeleeHit(Entity<MCWeaponValiComponent> entity, ref MeleeHitEvent args)
    {
        if (!args.IsHit || args.Handled)
            return;

        var ev = new MCWeaponValiMeleeHitEvent(args.User, args.HitEntities);
        RaiseLocalEvent(entity, ref ev);

        if (entity.Comp.Reagent is not { } reagent || !entity.Comp.ReagentData.TryGetValue(reagent, out var data))
            return;

        foreach (var target in args.HitEntities)
        {
            if (!HasComp<MobStateComponent>(target))
                continue;

            SpendDose(entity);
            var damage = args.BaseDamage + args.BonusDamage;
            foreach (var effect in data.Effects)
            {
                effect.Apply(target, args.User, entity.Comp.ReagentUsage, damage, EntityManager);
            }

            StartPriming(entity, args.User);
            break;
        }
    }
}
