using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.MotionDetector.Components;

/// <summary>
/// Tracks the operation of a handheld, rail-mounted, or helmet-mounted tactical sensor.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCMotionDetectorSystem))]
public sealed partial class MCMotionDetectorComponent : Component
{
    [DataField]
    public float Range = 16f;

    [DataField]
    public TimeSpan ScanInterval = TimeSpan.FromSeconds(1);

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Operator;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? MountedOn;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextScan;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool Scanning;
}

[Serializable, NetSerializable]
public enum MCMotionDetectorVisuals : byte
{
    Scanning,
}
