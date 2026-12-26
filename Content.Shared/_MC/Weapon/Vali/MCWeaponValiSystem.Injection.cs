using Content.Shared._MC.Weapon.Vali.Components;
using Content.Shared._MC.Weapon.Vali.Events.DoAfter;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;

namespace Content.Shared._MC.Weapon.Vali;

public sealed partial class MCWeaponValiSystem
{
    private void InitializeInjection()
    {
        SubscribeLocalEvent<MCWeaponValiComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<MCWeaponValiComponent, MCWeaponValiFillDoAfterEvent>(OnFillDoAfter);
    }

    private void OnInteractUsing(Entity<MCWeaponValiComponent> entity, ref InteractUsingEvent args)
    {
        if (args.Handled
            || _doAfter.IsRunning(entity.Comp.ReagentFillDoAfterId)
            || _doAfter.IsRunning(entity.Comp.ReagentSelectDoAfterId)
            || _doAfter.IsRunning(entity.Comp.HealDoAfterId)
            || !TryGetFillReagents(entity, args.Used, out _, out _, out _))
            return;

        var used = args.Used;
        var ev = new MCWeaponValiFillDoAfterEvent(used, EntityManager);
        var doAfterArgs = new DoAfterArgs(EntityManager, args.User, entity.Comp.ReagentFillDelay, ev, entity, entity, used)
        {
            NeedHand = true,
            BreakOnMove = true,
            BreakOnDamage = true,
            BreakOnDropItem = true,
            BreakOnHandChange = true,
        };

        args.Handled = _doAfter.TryStartDoAfter(doAfterArgs, out entity.Comp.ReagentFillDoAfterId);
    }

    private void OnFillDoAfter(Entity<MCWeaponValiComponent> entity, ref MCWeaponValiFillDoAfterEvent args)
    {
        if (entity.Comp.ReagentFillDoAfterId != args.DoAfter.Id)
            return;

        entity.Comp.ReagentFillDoAfterId = null;
        if (args.Cancelled || args.Handled
            || !TryGetEntity(args.UsedUid, out var used)
            || !TryGetFillReagents(entity, used.Value, out var solution, out var reagents, out var deleteContainer))
            return;

        foreach (var reagent in reagents)
        {
            var current = entity.Comp.Reagents.GetValueOrDefault(reagent.Reagent.Prototype);
            var amount = FixedPoint2.Min(reagent.Quantity, entity.Comp.ReagentCapacity - current);
            if (amount <= FixedPoint2.Zero)
                continue;

            _solutionContainer.RemoveReagent(solution, new ReagentQuantity(reagent.Reagent, amount));
            entity.Comp.Reagents[reagent.Reagent.Prototype] = current + amount;
        }

        if (entity.Comp.Reagents.Count > 0 && entity.Comp.SelectedReagent == null && entity.Comp.Reagent == null)
            SelectReagent(entity, reagents[0].Reagent.Prototype);

        Dirty(entity);
        args.Handled = true;
        if (deleteContainer)
            PredictedDel(used.Value);
    }

    private bool TryGetFillReagents(
        Entity<MCWeaponValiComponent> entity,
        EntityUid container,
        out Entity<SolutionComponent> solution,
        out List<ReagentQuantity> reagents,
        out bool deleteContainer)
    {
        solution = default;
        reagents = new List<ReagentQuantity>();
        deleteContainer = false;
        string solutionId;
        if (TryComp<SolutionSpikerComponent>(container, out var spiker))
        {
            solutionId = spiker.SourceSolution;
            deleteContainer = true;
        }
        else if (TryComp<HyposprayComponent>(container, out var spray) && !spray.OnlyAffectsMobs)
        {
            solutionId = spray.SolutionName;
        }
        else if (TryComp<DrawableSolutionComponent>(container, out var drawable))
        {
            solutionId = drawable.Solution;
        }
        else
        {
            return false;
        }

        if (!_solutionContainer.TryGetSolution(container, solutionId, out var solutionEntity, out var contents))
            return false;

        solution = solutionEntity.Value;
        foreach (var reagent in contents.Contents)
        {
            if (entity.Comp.ReagentData.ContainsKey(reagent.Reagent.Prototype)
                && entity.Comp.Reagents.GetValueOrDefault(reagent.Reagent.Prototype) < entity.Comp.ReagentCapacity)
                reagents.Add(reagent);
        }

        return reagents.Count > 0;
    }
}