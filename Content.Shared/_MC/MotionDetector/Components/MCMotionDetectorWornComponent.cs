using Content.Shared.Inventory;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.MotionDetector.Components;

/// <summary>
/// Allows an installed tactical sensor to operate from a configured equipment slot.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCMotionDetectorWornSystem))]
public sealed partial class MCMotionDetectorWornComponent : Component
{
    [DataField(required: true)]
    public SlotFlags Slots;

    [DataField]
    public LocId? ActivatePopup;

    [DataField]
    public LocId? DeactivatePopup;
}
