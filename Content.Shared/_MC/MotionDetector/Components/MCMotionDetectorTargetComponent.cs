using Robust.Shared.GameStates;

namespace Content.Shared._MC.MotionDetector.Components;

/// <summary>
/// Records recent movement for tactical sensor scans.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCMotionDetectorSystem))]
public sealed partial class MCMotionDetectorTargetComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan? LastMove;
}
