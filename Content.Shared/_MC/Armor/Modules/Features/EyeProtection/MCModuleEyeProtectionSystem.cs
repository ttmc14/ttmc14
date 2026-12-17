using Content.Shared._MC.Armor.Modules.Core;
using Content.Shared._MC.Armor.Modules.Core.Components;
using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared._MC.Armor.Modules.Features.EyeProtection.Components;
using Content.Shared._MC.Armor.Modules.Features.EyeProtection.Events;
using Content.Shared.Actions;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Inventory;
using Robust.Shared.Containers;
using Robust.Shared.Network;

namespace Content.Shared._MC.Armor.Modules.Features.EyeProtection;

public sealed class MCModuleEyeProtectionSystem : EntitySystem
{
    [Dependency] private readonly SharedActionsSystem _actions = null!;
    [Dependency] private readonly MCArmorModuleRelaySystem _mcArmorModuleRelay = null!;
    [Dependency] private readonly MCArmorModuleSharedSystem _armor = null!;
    [Dependency] private readonly INetManager _net = null!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCArmorModularClothingComponent, MCModuleEyeProtectionActionEvent>(_mcArmorModuleRelay.RelayEvent);
        SubscribeLocalEvent<MCArmorModularClothingComponent,
            InventoryRelayedEvent<GetEyeProtectionEvent>>(_mcArmorModuleRelay.RelayEvent);

        SubscribeLocalEvent<MCModuleEyeProtectionComponent, MCArmorModuleRelayedEvent<GetItemActionsEvent>>(OnGetAction);
        SubscribeLocalEvent<MCModuleEyeProtectionComponent, MCArmorModuleRelayedEvent<MCModuleEyeProtectionActionEvent>>(OnAction);
        SubscribeLocalEvent<MCModuleEyeProtectionComponent,
            MCArmorModuleRelayedEvent<GetEyeProtectionEvent>>(OnGetProtection);
        SubscribeLocalEvent<MCModuleEyeProtectionComponent, MCArmorModuleUserChangedEvent>(OnUserChanged);
        SubscribeLocalEvent<MCModuleEyeProtectionComponent, EntGotRemovedFromContainerMessage>(OnContainerRemoved);
    }

    private void OnGetAction(Entity<MCModuleEyeProtectionComponent> entity, ref MCArmorModuleRelayedEvent<GetItemActionsEvent> args)
    {
        if (_net.IsClient)
            return;

        _mcArmorModuleRelay.AddModuleAction(args.Args, ref entity.Comp.ActionUid, entity.Comp.ActionId);
        Dirty(entity);
    }

    private void OnAction(Entity<MCModuleEyeProtectionComponent> entity, ref MCArmorModuleRelayedEvent<MCModuleEyeProtectionActionEvent> args)
    {
        if (_net.IsClient || args.Args.Handled || entity.Comp.ActionUid != args.Args.Action.Owner ||
            _armor.GetUser(entity) != args.Args.Performer)
            return;

        args.Args.Handled = true;

        entity.Comp.Enabled = !entity.Comp.Enabled;
        Dirty(entity);

        _actions.SetToggled((args.Args.Action, args.Args.Action.Comp), entity.Comp.Enabled);
    }

    private static void OnGetProtection(
        Entity<MCModuleEyeProtectionComponent> entity,
        ref MCArmorModuleRelayedEvent<GetEyeProtectionEvent> args)
    {
        if (entity.Comp.Enabled)
            args.Args.Protection += entity.Comp.ProtectionTime;
    }

    private void OnUserChanged(
        Entity<MCModuleEyeProtectionComponent> entity,
        ref MCArmorModuleUserChangedEvent args)
    {
        if (_net.IsClient || args.OldUser == args.NewUser)
            return;

        Disable(entity);
    }

    private void OnContainerRemoved(
        Entity<MCModuleEyeProtectionComponent> entity,
        ref EntGotRemovedFromContainerMessage args)
    {
        if (_net.IsClient || !TryComp<MCArmorModularClothingComponent>(args.Container.Owner, out var armor) ||
            armor.ContainerId != args.Container.ID)
            return;

        Disable(entity);
    }

    private void Disable(Entity<MCModuleEyeProtectionComponent> entity)
    {
        if (!entity.Comp.Enabled)
            return;

        entity.Comp.Enabled = false;
        Dirty(entity);
        _actions.SetToggled(entity.Comp.ActionUid, false);
    }
}
