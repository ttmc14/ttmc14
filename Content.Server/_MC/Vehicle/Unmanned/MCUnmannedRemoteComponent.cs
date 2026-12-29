namespace Content.Server._MC.Vehicle.Unmanned;

/// <summary>
/// Links a handheld controller to a single vehicle until explicitly unpaired.
/// </summary>
[RegisterComponent]
[Access(typeof(MCUnmannedControlSystem))]
public sealed partial class MCUnmannedRemoteComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Vehicle;
}
