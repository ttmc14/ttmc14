using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared._MC.Armor.Modules.Features.Vali.Components;
using Content.Shared._MC.Armor.Modules.Features.Vali.Events;
using Content.Shared._MC.Popup;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;

namespace Content.Shared._MC.Armor.Modules.Features.Vali;

public sealed partial class MCModuleValiSystem
{
    [Dependency] private readonly SharedSolutionContainerSystem _solutions = null!;

    private static MCValiBoostProfile GetBoostProfile(MCModuleValiComponent component) =>
        component.Overcharged ? component.OverchargedBoost : component.StandardBoost;

    private void OnActionBoost(
        Entity<MCModuleValiComponent> entity,
        ref MCArmorModuleRelayedEvent<MCModuleValiBoostActionEvent> relayed)
    {
        var args = relayed.Args;
        if (!CanHandleAction(entity, args, BoostAction))
            return;

        var user = args.Performer;
        if (entity.Comp.Boosted)
        {
            args.Handled = true;
            StopBoost(entity, user);
            return;
        }

        if (_mobState.IsIncapacitated(user))
            return;

        if (_timing.CurTime < entity.Comp.BoostAvailableAt)
        {
            _popup.PopupLocEntServer(user, "mc-module-vali-recharging");
            return;
        }

        if (entity.Comp.Resource <= 0 || entity.Comp.Resource < GetBoostProfile(entity.Comp).BloodCost)
        {
            _popup.PopupLocEntServer(user, "mc-module-vali-insufficient-blood");
            return;
        }

        args.Handled = true;
        entity.Comp.Boosted = true;
        var active = EnsureComp<MCValiActiveBoostComponent>(entity);
        active.StartedAt = _timing.CurTime;
        active.NextDrain = active.StartedAt + entity.Comp.ResourceDrainTime;

        var ev = new MCValiBoostStartingEvent(user);
        RaiseLocalEvent(entity, ref ev);

        UpdateReagentBonuses(entity, active, user);
        SetActionToggled(entity.Comp, BoostAction, true);
        Dirty(entity);

        _mcArmorModuleShared.RefreshUser(user);
    }

    private void UpdateBoostedState(Entity<MCModuleValiComponent> entity, MCValiActiveBoostComponent active)
    {
        var user = entity.Comp.Wearer;
        if (user is not { } wearer || _mobState.IsDead(wearer))
        {
            StopUsingModule(entity, user);
            return;
        }

        var now = _timing.CurTime;
        var elapsed = now - active.StartedAt;

        UpdateNecrosisWarning(entity, active, wearer, elapsed);

        if (now < active.NextDrain)
            return;

        var profile = GetBoostProfile(entity.Comp);
        if (entity.Comp.Resource < profile.BloodCost)
        {
            _popup.PopupLocEntServer(wearer, "mc-module-vali-insufficient-blood");
            StopBoost(entity, wearer);
            return;
        }

        active.NextDrain = now + entity.Comp.ResourceDrainTime;

        SetResource(entity, entity.Comp.Resource - profile.BloodCost);

        _mcDamageable.AdjustBruteLoss(wearer, -profile.BruteHealing * active.BruteMultiplier);
        _mcDamageable.AdjustBurnLoss(wearer, -profile.BurnHealing * active.BurnMultiplier);
        _mcDamageable.AdjustToxLoss(wearer, -profile.ToxinMultiplier * active.ToxinHealing);

        var threshold = entity.Comp.NecrosisThreshold;
        if (entity.Comp.ConnectedWeaponUid is null || elapsed >= threshold)
            return;

        var remaining = 1 - (float) (elapsed / threshold);

        _stamina.ApplyDamage(wearer, -entity.Comp.StaminaRecovery * active.StaminaMultiplier * remaining);
    }

    private void UpdateNecrosisWarning(
        Entity<MCModuleValiComponent> entity,
        MCValiActiveBoostComponent active,
        EntityUid wearer,
        TimeSpan elapsed)
    {
        var component = entity.Comp;
        var stage = elapsed >= component.NecrosisThreshold ? MCValiNecrosisStage.Final :
            elapsed >= component.NecrosisDangerThreshold ? MCValiNecrosisStage.Danger :
            elapsed >= component.NecrosisWarningThreshold ? MCValiNecrosisStage.Warning : MCValiNecrosisStage.None;

        var previous = active.NecrosisStage;
        if (stage <= previous)
            return;

        active.NecrosisStage = stage;
        if (previous < MCValiNecrosisStage.Danger && stage >= MCValiNecrosisStage.Danger)
        {
            var visual = new MCValiNecrosisVisualChangedEvent(entity, true);
            RaiseLocalEvent(wearer, ref visual);
        }

        var key = stage switch
        {
            MCValiNecrosisStage.Final => "mc-module-vali-necrosis-final",
            MCValiNecrosisStage.Danger => "mc-module-vali-necrosis-danger",
            _ => "mc-module-vali-necrosis-warning",
        };

        _popup.PopupLocEntServer(wearer, key, PopupType.LargeCaution);
    }

    private void StopBoost(Entity<MCModuleValiComponent> entity, EntityUid? user)
    {
        if (!entity.Comp.Boosted)
            return;

        var now = _timing.CurTime;
        var elapsed = TryComp<MCValiActiveBoostComponent>(entity, out var active) ? now - active.StartedAt : TimeSpan.Zero;

        RemComp<MCValiActiveBoostComponent>(entity);

        entity.Comp.Boosted = false;
        entity.Comp.BoostAvailableAt = now + entity.Comp.RechargeTime;
        entity.Comp.MovementModifier = 1;

        SetActionToggled(entity.Comp, BoostAction, false);
        Dirty(entity);

        if (user is not { } wearer || TerminatingOrDeleted(wearer))
            return;

        if (active is { NecrosisStage: >= MCValiNecrosisStage.Danger })
        {
            var visual = new MCValiNecrosisVisualChangedEvent(entity, false);
            RaiseLocalEvent(wearer, ref visual);
        }

        _mcArmorModuleShared.RefreshUser(wearer);

        if (elapsed < entity.Comp.NecrosisThreshold)
            return;

        // MC tracks damage on the mob, so necrosis is represented by clone damage.
        var surplus = elapsed - entity.Comp.NecrosisThreshold;
        var count = entity.Comp.NecrosisRepeatInterval > TimeSpan.Zero
            ? 1 + (int) (surplus / entity.Comp.NecrosisRepeatInterval)
            : 1;

        _mcDamageable.AdjustCloneLoss(wearer, entity.Comp.NecrosisDamage * count);
        _popup.PopupLocEntServer(wearer, "mc-module-vali-necrosis-popup", PopupType.LargeCaution);
    }

    private void UpdateReagentBonuses(
        Entity<MCModuleValiComponent> entity,
        MCValiActiveBoostComponent active,
        EntityUid user)
    {
        if (!TryComp<BloodstreamComponent>(user, out var bloodstream) || !_solutions.TryGetSolution(user, bloodstream.ChemicalSolutionName, out _, out var solution))
            return;

        var slowdown = 0f;
        foreach (var (reagent, bonus) in entity.Comp.ReagentBonuses)
        {
            if (solution.GetTotalPrototypeQuantity(reagent) < bonus.Minimum)
                continue;

            active.BruteMultiplier += bonus.Brute;
            active.BurnMultiplier += bonus.Burn;
            active.ToxinHealing += bonus.Toxin;
            active.StaminaMultiplier += bonus.Stamina;
            slowdown += bonus.Slowdown;
        }

        entity.Comp.MovementModifier = 1 / MathF.Max(entity.Comp.MinimumSpeedDivisor, 1 + slowdown);
    }

    private static void OnRefreshSpeed(
        Entity<MCModuleValiComponent> entity,
        ref MCArmorModuleRelayedEvent<RefreshMovementSpeedModifiersEvent> args)
    {
        if (entity.Comp.Boosted)
            args.Args.ModifySpeed(entity.Comp.MovementModifier);
    }
}
