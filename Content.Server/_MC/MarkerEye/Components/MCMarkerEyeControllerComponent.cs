namespace Content.Server._MC.MarkerEye.Components;

/// <summary>
/// Tracks the entity being controlled while the player's body stays in the world.
/// </summary>
[RegisterComponent]
[Access(typeof(MCMarkerEyeControlSystem))]
public sealed partial class MCMarkerEyeControllerComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Target;
}
