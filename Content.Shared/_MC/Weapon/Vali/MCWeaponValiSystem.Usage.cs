using Content.Shared._MC.Weapon.Vali.Components;
using Content.Shared._MC.Weapon.Vali.Events.DoAfter;
using Content.Shared._MC.Weapon.Vali.Visual;
using Content.Shared._RMC14.Weapons.Common;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Weapon.Vali;

public sealed partial class MCWeaponValiSystem
{
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly SharedHandsSystem _hands = null!;

    private void InitializeUsage()
    {
        SubscribeLocalEvent<MCWeaponValiComponent, UniqueActionEvent>(OnPrimeAction);
        SubscribeLocalEvent<MCWeaponValiComponent, MCWeaponValiSelectReagentDoAfterEvent>(OnSelectReagentDoAfter);
    }

    private void OnPrimeAction(Entity<MCWeaponValiComponent> entity, ref UniqueActionEvent args)
    {
        StartPriming(entity, args.UserUid);
    }

    private void StartPriming(Entity<MCWeaponValiComponent> entity, EntityUid user)
    {
        if (entity.Comp.Reagent != null
            || entity.Comp.SelectedReagent is not { } reagent
            || !HasUsageAmount(entity, reagent)
            || !_hands.IsHolding(user, entity)
            || _doAfter.IsRunning(entity.Comp.ReagentSelectDoAfterId)
            || _doAfter.IsRunning(entity.Comp.ReagentFillDoAfterId)
            || _doAfter.IsRunning(entity.Comp.HealDoAfterId))
            return;

        var ev = new MCWeaponValiSelectReagentDoAfterEvent(reagent);
        var args = new DoAfterArgs(EntityManager, user, entity.Comp.ReagentSelectDelay, ev, entity, entity)
        {
            NeedHand = true,
            BreakOnDamage = true,
            BreakOnDropItem = true,
            BreakOnHandChange = true,
        };

        _doAfter.TryStartDoAfter(args, out entity.Comp.ReagentSelectDoAfterId);
    }

    private void OnSelectReagentDoAfter(Entity<MCWeaponValiComponent> entity, ref MCWeaponValiSelectReagentDoAfterEvent args)
    {
        if (entity.Comp.ReagentSelectDoAfterId != args.DoAfter.Id)
            return;

        entity.Comp.ReagentSelectDoAfterId = null;
        if (args.Cancelled || args.Handled
            || entity.Comp.Reagent != null
            || entity.Comp.SelectedReagent != args.ReagentId
            || !_hands.IsHolding(args.User, entity)
            || !HasUsageAmount(entity, args.ReagentId))
            return;

        var remaining = entity.Comp.Reagents[args.ReagentId] - entity.Comp.ReagentUsage;
        if (remaining > 0)
            entity.Comp.Reagents[args.ReagentId] = remaining;
        else
            entity.Comp.Reagents.Remove(args.ReagentId);

        SetPrimedReagent(entity, args.ReagentId);
        args.Handled = true;
    }

    /// <summary>
    /// Returns the amount in the reservoir, excluding the prepared dose.
    /// </summary>
    public FixedPoint2 GetStoredReagentAmount(Entity<MCWeaponValiComponent> entity, ProtoId<ReagentPrototype> reagent)
    {
        return entity.Comp.Reagents.GetValueOrDefault(reagent);
    }

    private static bool HasUsageAmount(Entity<MCWeaponValiComponent> entity, ProtoId<ReagentPrototype> reagentId)
    {
        return entity.Comp.ReagentData.ContainsKey(reagentId)
            && entity.Comp.Reagents.TryGetValue(reagentId, out var quantity)
            && quantity >= entity.Comp.ReagentUsage;
    }

    private void SelectReagent(Entity<MCWeaponValiComponent> entity, ProtoId<ReagentPrototype>? reagent)
    {
        entity.Comp.SelectedReagent = reagent;

        if (entity.Comp.ActionSelectReagent is { } actionUid)
        {
            var icon = reagent is { } id && entity.Comp.ReagentData.TryGetValue(id, out var data)
                ? data.Icon
                : entity.Comp.ReagentDefaultIcon;
            _actions.SetIcon(actionUid, icon);
        }

        Dirty(entity);
    }

    private void SetPrimedReagent(Entity<MCWeaponValiComponent> entity, ProtoId<ReagentPrototype>? reagent)
    {
        entity.Comp.Reagent = reagent;
        var state = reagent?.Id ?? string.Empty;
        _appearance.SetData(entity, MCWeaponValiVisuals.ReagentId, state);

        var parent = Transform(entity).ParentUid;
        if (parent.IsValid() && !HasComp<MapGridComponent>(parent))
            _appearance.SetData(parent, MCWeaponValiVisuals.ReagentId, state);

        Dirty(entity);
    }

    private void SpendDose(Entity<MCWeaponValiComponent> entity)
    {
        var reagent = entity.Comp.Reagent;
        SetPrimedReagent(entity, null);
        if (reagent is { } id && !entity.Comp.Reagents.ContainsKey(id))
            SelectReagent(entity, null);
    }
}
