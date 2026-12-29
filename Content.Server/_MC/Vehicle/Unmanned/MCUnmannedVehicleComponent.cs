namespace Content.Server._MC.Vehicle.Unmanned;

/// <summary>
/// Tracks a vehicle's paired remote.
/// </summary>
[RegisterComponent]
[Access(typeof(MCUnmannedControlSystem))]
public sealed partial class MCUnmannedVehicleComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Controller;
}
