using Content.Shared._MC.Damage;
using Content.Shared._MC.Mob.Stamina;
using Content.Shared._MC.Weapon.Vali.Components;
using Content.Shared._MC.Weapon.Vali.Events.DoAfter;
using Content.Shared._RMC14.Marines.Skills;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.CombatMode;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Weapon.Vali;

public sealed partial class MCWeaponValiSystem
{
    private static readonly ProtoId<ReagentPrototype> Bicaridine = "MCBicaridine";
    private static readonly EntProtoId<SkillDefinitionComponent> MedicalSkill = "MCSkillMedical";

    [Dependency] private readonly MCDamageableSystem _damageable = null!;
    [Dependency] private readonly MCStaminaSystem _stamina = null!;
    [Dependency] private readonly MobStateSystem _mobState = null!;
    [Dependency] private readonly SharedCombatModeSystem _combatMode = null!;
    [Dependency] private readonly SkillsSystem _skills = null!;

    private void InitializeHealing()
    {
        SubscribeLocalEvent<MCWeaponValiComponent, AfterInteractEvent>(OnHealInteract);
        SubscribeLocalEvent<MCWeaponValiComponent, MCWeaponValiHealDoAfterEvent>(OnHealDoAfter);
    }

    private void OnHealInteract(Entity<MCWeaponValiComponent> entity, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target
            || entity.Comp.Reagent != Bicaridine
            || _combatMode.IsInCombatMode(args.User)
            || !_mobState.IsAlive(target) && !_mobState.IsCritical(target)
            || !_hands.IsHolding(args.User, entity))
            return;

        var heal = new DoAfterArgs(
            EntityManager,
            args.User,
            TimeSpan.FromSeconds(2),
            new MCWeaponValiHealDoAfterEvent(),
            entity,
            target,
            entity)
        {
            NeedHand = true,
            BreakOnDamage = true,
            BreakOnDropItem = true,
            BreakOnHandChange = true,
            BreakOnMove = true,
            RequireCanInteract = true,
        };

        if (!_doAfter.TryStartDoAfter(heal, out entity.Comp.HealDoAfterId))
            return;

        SpendDose(entity);
        args.Handled = true;
    }

    private void OnHealDoAfter(Entity<MCWeaponValiComponent> entity, ref MCWeaponValiHealDoAfterEvent args)
    {
        if (entity.Comp.HealDoAfterId != args.DoAfter.Id)
            return;

        entity.Comp.HealDoAfterId = null;
        if (args.Handled || args.Target is not { } target)
            return;

        if (_mobState.IsAlive(target) || _mobState.IsCritical(target))
        {
            if (args.Cancelled)
            {
                _damageable.AdjustBruteLoss(target, -5);
                _stamina.ApplyDamage(target, -30);
            }
            else
            {
                var heal = 10 + _skills.GetSkill(args.User, MedicalSkill) * 5;
                _damageable.AdjustBruteLoss(target, -heal);
            }
        }

        args.Handled = true;
        StartPriming(entity, args.User);
    }
}
