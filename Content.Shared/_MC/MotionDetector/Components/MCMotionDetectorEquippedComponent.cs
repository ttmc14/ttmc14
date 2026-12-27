using Content.Shared.Inventory;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.MotionDetector.Components;

/// <summary>
/// Allows an active tactical sensor to keep scanning in specified inventory slots.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCMotionDetectorEquippedSystem))]
public sealed partial class MCMotionDetectorEquippedComponent : Component
{
    [DataField(required: true)]
    public SlotFlags Slots;
}
