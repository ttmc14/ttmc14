using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.MotionDetector.Events;

/// <summary>
/// A position sampled by the tactical sensor without a reference to the detected entity.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct MCMotionDetectorBlip(NetCoordinates Position, bool Hostile);

/// <summary>
/// Sends a tactical sensor scan only to its operator.
/// </summary>
[Serializable, NetSerializable]
public sealed class MCMotionDetectorScanEvent(NetEntity detector, NetEntity user, MCMotionDetectorBlip[] blips)
    : EntityEventArgs
{
    public readonly NetEntity Detector = detector;
    public readonly NetEntity User = user;
    public readonly MCMotionDetectorBlip[] Blips = blips;
}
