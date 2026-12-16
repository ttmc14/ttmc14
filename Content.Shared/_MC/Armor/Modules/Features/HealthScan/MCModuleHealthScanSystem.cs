using Content.Shared._MC.Armor.Modules.Core;
using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared._MC.Armor.Modules.Features.HealthScan.Components;
using Content.Shared._MC.Armor.Modules.Features.HealthScan.Events;
using Content.Shared._RMC14.Medical.Scanner;
using Content.Shared.Actions;
using Robust.Shared.Containers;
using Robust.Shared.Network;

namespace Content.Shared._MC.Armor.Modules.Features.HealthScan;

public sealed class MCModuleHealthScanSystem : EntitySystem
{
    [Dependency] private readonly SharedUserInterfaceSystem _ui = null!;
    [Dependency] private readonly HealthScannerSystem _rmcHealthScanner = null!;
    [Dependency] private readonly MCArmorModuleSharedSystem _mcArmorModuleShared = null!;
    [Dependency] private readonly MCArmorModuleRelaySystem _mcArmorModuleRelay = null!;
    [Dependency] private readonly INetManager _net = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCModuleHealthScanComponent, MCArmorModuleRelayedEvent<GetItemActionsEvent>>(OnGetAction);
        SubscribeLocalEvent<MCModuleHealthScanComponent,
            MCArmorModuleRelayedEvent<MCModuleHealthScanActionEvent>>(OnActionMedicalScan);
        SubscribeLocalEvent<MCModuleHealthScanComponent, BoundUIOpenedEvent>(OnScannerOpened);
        SubscribeLocalEvent<MCModuleHealthScanComponent, BoundUIClosedEvent>(OnScannerClosed);
        SubscribeLocalEvent<MCModuleHealthScanComponent, MCArmorModuleUserChangedEvent>(OnWearerChanged);
        SubscribeLocalEvent<MCModuleHealthScanComponent, EntGotRemovedFromContainerMessage>(OnModuleRemoved);
    }

    private void OnGetAction(
        Entity<MCModuleHealthScanComponent> entity, ref MCArmorModuleRelayedEvent<GetItemActionsEvent> args)
    {
        if (_net.IsClient)
            return;

        _mcArmorModuleRelay.AddModuleAction(args.Args, ref entity.Comp.ActionUid, entity.Comp.ActionId);
    }

    private void OnActionMedicalScan(
        Entity<MCModuleHealthScanComponent> entity,
        ref MCArmorModuleRelayedEvent<MCModuleHealthScanActionEvent> relayedArgs)
    {
        var args = relayedArgs.Args;
        if (_net.IsClient || args.Handled || args.Action.Owner != entity.Comp.ActionUid ||
            _mcArmorModuleShared.GetUser(entity) != args.Performer)
            return;

        args.Handled = _ui.TryOpenUi(entity.Owner, HealthScannerUIKey.Key, args.Performer);
    }

    private void OnScannerOpened(Entity<MCModuleHealthScanComponent> entity, ref BoundUIOpenedEvent args)
    {
        if (_net.IsClient || !Equals(args.UiKey, HealthScannerUIKey.Key))
            return;

        if (_mcArmorModuleShared.GetUser(entity) != args.Actor ||
            !TryComp<HealthScannerComponent>(entity, out var scanner))
        {
            _ui.CloseUi(entity.Owner, HealthScannerUIKey.Key, args.Actor);
            return;
        }

        scanner.Target = args.Actor;
        Dirty(entity.Owner, scanner);
        _rmcHealthScanner.UpdateUI((entity.Owner, scanner));
    }

    private void OnScannerClosed(Entity<MCModuleHealthScanComponent> entity, ref BoundUIClosedEvent args)
    {
        if (_net.IsClient || !Equals(args.UiKey, HealthScannerUIKey.Key) ||
            !TryComp<HealthScannerComponent>(entity, out var scanner) || scanner.Target != args.Actor)
            return;

        scanner.Target = null;
        Dirty(entity.Owner, scanner);
        _ui.SetUiState(entity.Owner, HealthScannerUIKey.Key, null);
    }

    private void OnWearerChanged(Entity<MCModuleHealthScanComponent> entity, ref MCArmorModuleUserChangedEvent args)
    {
        if (!_net.IsClient && args.OldUser is { } wearer && wearer != args.NewUser)
        {
            _ui.CloseUi(entity.Owner, HealthScannerUIKey.Key, wearer);
        }
    }

    private void OnModuleRemoved(
        Entity<MCModuleHealthScanComponent> entity, ref EntGotRemovedFromContainerMessage args)
    {
        if (!_net.IsClient)
        {
            _ui.CloseUi(entity.Owner, HealthScannerUIKey.Key);
        }
    }
}
