using Content.Shared._MC.Armor.Modules.Core;
using Content.Shared._MC.Armor.Modules.Core.Components;
using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared._MC.MotionDetector.Components;
using Content.Shared._MC.MotionDetector.Events;
using Content.Shared._MC.Popup;
using Content.Shared.Inventory;
using Content.Shared.Popups;
using Robust.Shared.Containers;
using Robust.Shared.Network;

namespace Content.Shared._MC.MotionDetector;

/// <summary>
/// Controls an installed sensor through the wearer's armor module action.
/// </summary>
public sealed partial class MCMotionDetectorWornSystem : EntitySystem
{
    [Dependency] private MCArmorModuleSharedSystem _armor = null!;
    [Dependency] private MCArmorModuleActivationSystem _activation = null!;
    [Dependency] private MCMotionDetectorSystem _detector = null!;
    [Dependency] private InventorySystem _inventory = null!;
    [Dependency] private INetManager _net = null!;
    [Dependency] private SharedPopupSystem _popup = null!;

    [SubscribeLocalEvent]
    private void OnCanOperate(
        Entity<MCMotionDetectorWornComponent> detector,
        ref MCMotionDetectorCanOperateEvent args) =>
        args.Allowed = _armor.GetUser(detector) == args.User &&
                       _inventory.InSlotWithFlags(Transform(detector).ParentUid, detector.Comp.Slots);

    [SubscribeLocalEvent]
    private void OnActivate(Entity<MCMotionDetectorWornComponent> detector, ref MCArmorModuleActivateEvent args)
    {
        if (_net.IsClient || args.Handled)
            return;

        if (!_detector.TryToggleOperator(detector, args.User, out var enabled))
            return;

        if ((enabled ? detector.Comp.ActivatePopup : detector.Comp.DeactivatePopup) is { } popup)
            _popup.PopupLocEntServer(args.User, popup);

        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnOperatorChanged(
        Entity<MCMotionDetectorWornComponent> detector,
        ref MCMotionDetectorOperatorChangedEvent args)
    {
        if (_net.IsClient)
            return;

        _activation.SetToggled(detector, args.Operator is not null);
    }

    [SubscribeLocalEvent]
    private void OnWearerChanged(
        Entity<MCMotionDetectorWornComponent> detector,
        ref MCArmorModuleUserChangedEvent args)
    {
        if (_net.IsClient || _detector.GetOperator(detector) == args.NewUser)
            return;

        _detector.TrySetOperator(detector, null);
    }

    [SubscribeLocalEvent]
    private void OnRemovedFromArmor(
        Entity<MCMotionDetectorWornComponent> detector,
        ref EntGotRemovedFromContainerMessage args)
    {
        if (_net.IsClient || !TryComp<MCArmorModularClothingComponent>(args.Container.Owner, out var armor) ||
            armor.ContainerId != args.Container.ID)
            return;

        _detector.TrySetOperator(detector, null);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<MCMotionDetectorWornComponent> detector, ref ComponentShutdown args)
    {
        if (_net.IsClient)
            return;

        _detector.TrySetOperator(detector, null);
        _activation.SetToggled(detector, false);
    }
}
