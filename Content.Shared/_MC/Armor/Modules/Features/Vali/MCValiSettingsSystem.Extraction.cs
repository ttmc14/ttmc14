using Content.Shared._MC.Armor.Modules.Features.Vali.Components;
using Content.Shared._MC.Armor.Modules.Features.Vali.Events;
using Content.Shared._MC.Popup;
using Content.Shared.Chemistry.Components;
using Content.Shared.DoAfter;

namespace Content.Shared._MC.Armor.Modules.Features.Vali;

public sealed partial class MCValiSettingsSystem
{
    private void StartExtraction(Entity<MCValiSettingsComponent> entity, EntityUid user)
    {
        if (_doAfter.IsRunning(entity.Comp.PendingExtraction))
        {
            _popup.PopupLocEntServer(user, "mc-module-vali-operation-busy");
            return;
        }

        if (!_hands.TryGetActiveItem(user, out var item) || !CanExtract(entity, item.Value))
        {
            PopupExtractionUnavailable(entity.Comp, user);
            return;
        }

        var args = new DoAfterArgs(EntityManager, user, entity.Comp.ExtractionTime,
            new MCValiExtractBloodDoAfterEvent(), entity, user, item)
        {
            BreakOnDamage = true,
            BreakOnDropItem = true,
            BreakOnHandChange = true,
            CancelDuplicate = false,
        };
        _doAfter.TryStartDoAfter(args, out entity.Comp.PendingExtraction);
    }

    private void OnExtractionFinished(Entity<MCValiSettingsComponent> entity, ref MCValiExtractBloodDoAfterEvent args)
    {
        if (_net.IsClient || entity.Comp.PendingExtraction != args.DoAfter.Id)
            return;

        entity.Comp.PendingExtraction = null;
        if (args.Handled || !CanUseSettings(entity, args.User))
            return;

        if (args.Cancelled)
        {
            _popup.PopupLocEntServer(args.User, "mc-module-vali-transfer-interrupted");
            return;
        }

        if (args.Used is not { } item || !_hands.IsHolding(args.User, item) || !CanExtract(entity, item) ||
            !_solutions.TryGetRefillableSolution(item, out var target, out _) ||
            !_solutions.TryAddReagent(target.Value, entity.Comp.ExtractionReagent, entity.Comp.ExtractionAmount,
                out var transferred) || transferred <= 0)
        {
            PopupExtractionUnavailable(entity.Comp, args.User);
            return;
        }

        args.Handled = true;
        _vali.SpendResource(entity, transferred);
        _popup.PopupEntServer(Loc.GetString("mc-module-vali-blood-extracted", ("amount", transferred.Double())),
            args.User);
        args.Repeat = CanExtract(entity, item);
        if (args.Repeat)
        {
            entity.Comp.PendingExtraction = args.DoAfter.Id;
        }
    }

    private bool CanExtract(Entity<MCValiSettingsComponent> entity, EntityUid item)
    {
        var amount = entity.Comp.ExtractionAmount;
        return amount > 0 && !_openable.IsClosed(item) && _vali.HasResource(entity, amount) &&
            HasComp<SolutionTransferComponent>(item) &&
            _solutions.TryGetRefillableSolution(item, out _, out var solution) && solution.AvailableVolume >= amount;
    }

    private void PopupExtractionUnavailable(MCValiSettingsComponent comp, EntityUid user)
    {
        var message = Loc.GetString("mc-module-vali-cannot-extract", ("amount", comp.ExtractionAmount.Double()));
        _popup.PopupEntServer(message, user);
    }
}
