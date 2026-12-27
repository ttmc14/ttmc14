using Content.Shared._MC.MotionDetector.Components;
using Content.Shared._MC.MotionDetector.Events;
using Content.Shared.Inventory;
using Robust.Shared.Network;

namespace Content.Shared._MC.MotionDetector;

/// <summary>
/// Operates sensors equipped directly in an allowed inventory slot.
/// </summary>
public sealed partial class MCMotionDetectorEquippedSystem : EntitySystem
{
    [Dependency] private MCMotionDetectorSystem _detector = null!;
    [Dependency] private InventorySystem _inventory = null!;
    [Dependency] private INetManager _net = null!;

    [SubscribeLocalEvent]
    private void OnCanOperate(
        Entity<MCMotionDetectorEquippedComponent> detector,
        ref MCMotionDetectorCanOperateEvent args) =>
        args.Allowed |= IsEquipped(detector, args.User);

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<MCMotionDetectorEquippedComponent> detector, ref ComponentShutdown args)
    {
        if (_net.IsClient || _detector.GetOperator(detector) is not { } user || !IsEquipped(detector, user))
            return;

        _detector.TrySetOperator(detector, null);
    }

    private bool IsEquipped(Entity<MCMotionDetectorEquippedComponent> detector, EntityUid user) =>
        _inventory.TryGetContainingSlot(detector.Owner, out var slot) &&
        (slot.SlotFlags & detector.Comp.Slots) != SlotFlags.NONE &&
        _inventory.TryGetSlotEntity(user, slot.Name, out var item) && item == detector.Owner;
}
