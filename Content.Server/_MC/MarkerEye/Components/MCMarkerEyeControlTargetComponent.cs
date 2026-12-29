namespace Content.Server._MC.MarkerEye.Components;

/// <summary>
/// Allows a player to temporarily take control of this entity through MarkerEye.
/// </summary>
[RegisterComponent]
[Access(typeof(MCMarkerEyeControlSystem))]
public sealed partial class MCMarkerEyeControlTargetComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Operator;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Mind;
}
