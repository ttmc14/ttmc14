using Content.Shared._MC.Armor.Modules.Core;
using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared._MC.Armor.Modules.Features.Injector.Components;
using Content.Shared._MC.Armor.Modules.Features.Injector.Events;
using Content.Shared._MC.Popup;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Armor.Modules.Features.Injector;

public sealed partial class MCModuleInjectorSystem : EntitySystem
{
    [Dependency] private readonly MCArmorModuleSharedSystem _armor = null!;
    [Dependency] private readonly MCArmorModuleRelaySystem _relay = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly ActionBlockerSystem _blocker = null!;
    [Dependency] private readonly SharedHandsSystem _hands = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;
    [Dependency] private readonly OpenableSystem _openable = null!;
    [Dependency] private readonly IPrototypeManager _prototypes = null!;
    [Dependency] private readonly SharedSolutionContainerSystem _solutions = null!;
    [Dependency] private readonly SolutionTransferSystem _transfer = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCModuleInjectorComponent, MCArmorModuleRelayedEvent<GetItemActionsEvent>>(OnGetActions);
        SubscribeLocalEvent<MCModuleInjectorComponent, MCArmorModuleRelayedEvent<ExaminedEvent>>(OnExamined);
        SubscribeLocalEvent<MCModuleInjectorComponent,
            MCArmorModuleRelayedEvent<MCModuleInjectorTransferActionEvent>>(OnTransfer);
        SubscribeLocalEvent<MCModuleInjectorComponent,
            MCArmorModuleRelayedEvent<MCModuleInjectorInjectActionEvent>>(OnInject);
        SubscribeLocalEvent<MCModuleInjectorComponent, MCModuleInjectorTransferDoAfterEvent>(OnTransferFinished);
        SubscribeLocalEvent<MCModuleInjectorComponent, MCModuleInjectionRequestedEvent>(OnInjectionRequested);
        SubscribeLocalEvent<MCModuleInjectorComponent, MCArmorModuleUserChangedEvent>(OnWearerChanged);
        SubscribeLocalEvent<MCModuleInjectorComponent, EntGotRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<MCModuleInjectorComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnGetActions(
        Entity<MCModuleInjectorComponent> entity,
        ref MCArmorModuleRelayedEvent<GetItemActionsEvent> args)
    {
        if (_net.IsClient)
            return;

        _relay.AddModuleAction(args.Args, ref entity.Comp.TransferActionUid, entity.Comp.TransferAction);
        _relay.AddModuleAction(args.Args, ref entity.Comp.InjectActionUid, entity.Comp.InjectAction);
    }

    private void OnExamined(
        Entity<MCModuleInjectorComponent> entity, ref MCArmorModuleRelayedEvent<ExaminedEvent> relayed)
    {
        var args = relayed.Args;
        if (_armor.GetUser(entity) != args.Examiner ||
            !_solutions.TryGetSolution(entity.Owner, entity.Comp.Solution, out _, out var medication))
            return;

        using var group = args.PushGroup(nameof(MCModuleInjectorComponent));
        args.PushText(Loc.GetString("mc-module-injector-reservoir",
            ("amount", medication.Volume.Double()), ("capacity", medication.MaxVolume.Double())));
        foreach (var (reagent, amount) in medication.GetReagentPrototypes(_prototypes))
        {
            args.PushText(Loc.GetString("mc-module-injector-reservoir-reagent",
                ("reagent", reagent.LocalizedName), ("amount", amount.Double())));
        }
    }

    private bool CanUse(EntityUid module, EntityUid wearer)
    {
        return _armor.GetUser(module) == wearer && _blocker.CanInteract(wearer, module);
    }

    private void OnInject(
        Entity<MCModuleInjectorComponent> entity,
        ref MCArmorModuleRelayedEvent<MCModuleInjectorInjectActionEvent> relayed)
    {
        var args = relayed.Args;
        if (_net.IsClient || args.Handled || args.Action.Owner != entity.Comp.InjectActionUid ||
            !CanUse(entity, args.Performer))
            return;

        args.Handled = true;
        if (!TryInject(entity, args.Performer))
        {
            _popup.PopupLocEntServer(args.Performer, "mc-module-injector-cannot-inject");
        }
    }

    private void OnInjectionRequested(
        Entity<MCModuleInjectorComponent> entity, ref MCModuleInjectionRequestedEvent args)
    {
        if (!_net.IsClient && CanUse(entity, args.Wearer))
        {
            TryInject(entity, args.Wearer);
        }
    }

    private bool TryInject(Entity<MCModuleInjectorComponent> entity, EntityUid wearer)
    {
        if (!TryComp<BloodstreamComponent>(wearer, out var bloodstream) ||
            !_solutions.TryGetSolution(wearer, bloodstream.ChemicalSolutionName, out var blood, out var chemicals) ||
            !_solutions.TryGetSolution(entity.Owner, entity.Comp.Solution, out var tank, out var medication))
            return false;

        var amount = FixedPoint2.Min(entity.Comp.InjectionLimit, medication.Volume, chemicals.AvailableVolume);
        if (amount <= 0)
            return false;

        var transferred = _transfer.Transfer(wearer, entity, tank.Value, wearer, blood.Value, amount);
        if (transferred <= 0)
            return false;

        PopupAmount(wearer, "mc-module-injector-injected", transferred);
        return true;
    }

    private void OnWearerChanged(Entity<MCModuleInjectorComponent> entity, ref MCArmorModuleUserChangedEvent args)
    {
        if (!_net.IsClient && args.OldUser != args.NewUser)
        {
            CancelTransfer(entity.Comp);
        }
    }

    private void OnRemoved(Entity<MCModuleInjectorComponent> entity, ref EntGotRemovedFromContainerMessage args)
    {
        if (!_net.IsClient)
        {
            CancelTransfer(entity.Comp);
        }
    }

    private void OnShutdown(Entity<MCModuleInjectorComponent> entity, ref ComponentShutdown args)
    {
        if (!_net.IsClient)
        {
            CancelTransfer(entity.Comp);
        }
    }

    private void CancelTransfer(MCModuleInjectorComponent component)
    {
        var operation = component.PendingTransfer;
        component.PendingTransfer = null;
        _doAfter.Cancel(operation);
    }

    private void PopupAmount(EntityUid user, LocId key, FixedPoint2 amount)
    {
        if (amount > 0)
        {
            _popup.PopupEntServer(Loc.GetString(key, ("amount", amount.Double())), user);
        }
    }
}
