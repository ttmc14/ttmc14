using System.Diagnostics.CodeAnalysis;
using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared._MC.Armor.Modules.Features.Injector.Components;
using Content.Shared._MC.Armor.Modules.Features.Injector.Events;
using Content.Shared._MC.Popup;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.DoAfter;

namespace Content.Shared._MC.Armor.Modules.Features.Injector;

public sealed partial class MCModuleInjectorSystem
{
    private void OnTransfer(
        Entity<MCModuleInjectorComponent> entity,
        ref MCArmorModuleRelayedEvent<MCModuleInjectorTransferActionEvent> relayed)
    {
        var action = relayed.Args;
        if (_net.IsClient || action.Handled || action.Action.Owner != entity.Comp.TransferActionUid ||
            !CanUse(entity, action.Performer))
            return;

        action.Handled = true;
        var user = action.Performer;
        if (_doAfter.IsRunning(entity.Comp.PendingTransfer))
        {
            _popup.PopupLocEntServer(user, "mc-module-injector-transfer-busy");
            return;
        }

        if (!_hands.TryGetActiveItem(user, out var item) || !CanTransfer(entity, item.Value, out var filling))
        {
            _popup.PopupLocEntServer(user, "mc-module-injector-cannot-transfer");
            return;
        }

        var args = new DoAfterArgs(EntityManager, user, entity.Comp.TransferTime,
            new MCModuleInjectorTransferDoAfterEvent { Filling = filling }, entity, user, item)
        {
            BreakOnDamage = true,
            BreakOnDropItem = true,
            BreakOnHandChange = true,
            CancelDuplicate = false,
        };
        _doAfter.TryStartDoAfter(args, out entity.Comp.PendingTransfer);
    }

    private void OnTransferFinished(
        Entity<MCModuleInjectorComponent> entity, ref MCModuleInjectorTransferDoAfterEvent args)
    {
        if (_net.IsClient || entity.Comp.PendingTransfer != args.DoAfter.Id)
            return;

        entity.Comp.PendingTransfer = null;
        if (args.Handled || !CanUse(entity, args.User))
            return;

        if (args.Cancelled)
        {
            _popup.PopupLocEntServer(args.User, "mc-module-injector-transfer-interrupted");
            return;
        }

        if (args.Used is not { } item || !_hands.IsHolding(args.User, item) ||
            !CanTransfer(entity, item, out var filling) || args.Filling != filling)
        {
            _popup.PopupLocEntServer(args.User, "mc-module-injector-cannot-transfer");
            return;
        }

        args.Handled = true;
        TransferMedication(entity, args.User, item);
    }

    private bool CanTransfer(Entity<MCModuleInjectorComponent> entity, EntityUid item, out bool filling)
    {
        filling = false;
        if (_openable.IsClosed(item) ||
            !_solutions.TryGetSolution(entity.Owner, entity.Comp.Solution, out _, out var medication))
            return false;

        filling = TryGetMedicationSource(item, out _, out var source) && source.Volume > 0;
        if (filling)
            return medication.AvailableVolume > 0;

        return medication.Volume > 0 && _solutions.TryGetRefillableSolution(item, out _, out var target) &&
            target.Volume == 0 && target.AvailableVolume > 0;
    }

    private bool TryGetMedicationSource(
        EntityUid item,
        [NotNullWhen(true)] out Entity<SolutionComponent>? solution,
        [NotNullWhen(true)] out Solution? contents)
    {
        if (HasComp<PillComponent>(item) && TryComp<SolutionSpikerComponent>(item, out var spiker))
            return _solutions.TryGetSolution(item, spiker.SourceSolution, out solution, out contents);

        return _solutions.TryGetDrainableSolution(item, out solution, out contents);
    }

    private void TransferMedication(Entity<MCModuleInjectorComponent> entity, EntityUid user, EntityUid item)
    {
        if (!_solutions.TryGetSolution(entity.Owner, entity.Comp.Solution, out var tank, out var medication))
            return;

        if (TryGetMedicationSource(item, out var source, out var contents) && contents.Volume > 0)
        {
            var pill = HasComp<PillComponent>(item);
            var dose = pill ? contents.Volume :
                TryComp<SolutionTransferComponent>(item, out var transfer) ? transfer.TransferAmount :
                entity.Comp.TransferAmount;

            var transferred = _transfer.Transfer(user, item, source.Value, entity, tank.Value, dose);
            PopupAmount(user, "mc-module-injector-loaded", transferred);
            if (pill && contents.Volume == 0)
            {
                QueueDel(item);
            }

            return;
        }

        if (_solutions.TryGetRefillableSolution(item, out var target, out _) && medication.Volume > 0)
        {
            var transferred = _transfer.Transfer(user, entity, tank.Value, item, target.Value,
                entity.Comp.TransferAmount);
            PopupAmount(user, "mc-module-injector-unloaded", transferred);
        }
    }
}
