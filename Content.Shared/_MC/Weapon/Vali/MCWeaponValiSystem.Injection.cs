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
            || !TryGetFillReagent(entity, args.Used, out _, out _, out _))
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
            || !TryGetFillReagent(entity, used.Value, out var solution, out var reagent, out var deleteContainer))
            return;

        var current = entity.Comp.Reagents.GetValueOrDefault(reagent.Reagent.Prototype);
        var amount = FixedPoint2.Min(reagent.Quantity, entity.Comp.ReagentCapacity - current);
        _solutionContainer.RemoveReagent(solution, new ReagentQuantity(reagent.Reagent, amount));
        entity.Comp.Reagents[reagent.Reagent.Prototype] = current + amount;

        if (entity.Comp.Reagents.Count == 1 && entity.Comp.SelectedReagent == null && entity.Comp.Reagent == null)
            SelectReagent(entity, reagent.Reagent.Prototype);

        Dirty(entity);
        args.Handled = true;
        if (deleteContainer)
            PredictedDel(used.Value);
    }

    private bool TryGetFillReagent(
        Entity<MCWeaponValiComponent> entity,
        EntityUid container,
        out Entity<SolutionComponent> solution,
        out ReagentQuantity reagent,
        out bool deleteContainer)
    {
        solution = default;
        reagent = default;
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

        if (!_solutionContainer.TryGetSolution(container, solutionId, out var solutionEntity, out var contents)
            || contents.Contents.Count != 1)
            return false;

        solution = solutionEntity.Value;
        reagent = contents.Contents[0];
        return entity.Comp.ReagentData.ContainsKey(reagent.Reagent.Prototype)
            && entity.Comp.Reagents.GetValueOrDefault(reagent.Reagent.Prototype) < entity.Comp.ReagentCapacity;
    }
}
