using Content.Shared.DoAfter;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.Vehicle.Unmanned.Components;

/// <summary>
/// Configures the arming sequence of an explosive installed on a vehicle.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCUnmannedDetonatorSystem))]
public sealed partial class MCUnmannedDetonatorComponent : Component
{
    /// <summary>
    /// How long the mounted charge takes to arm.
    /// </summary>
    [DataField]
    public TimeSpan DetonationDelay;

    /// <summary>
    /// Vehicle movement speed multiplier while the charge arms.
    /// </summary>
    [DataField]
    public float ArmingSpeedMultiplier = 1f;

    [ViewVariables(VVAccess.ReadWrite)]
    public DoAfterId? Pending;

    [DataField]
    public bool DestroyVehicle;

    [DataField]
    public bool ReleaseControl;
}
