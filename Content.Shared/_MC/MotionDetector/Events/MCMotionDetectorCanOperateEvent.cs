namespace Content.Shared._MC.MotionDetector.Events;

/// <summary>
/// Lets an installed sensor supply its equipment requirements for the proposed operator.
/// </summary>
[ByRefEvent]
public record struct MCMotionDetectorCanOperateEvent(EntityUid User, bool Allowed);
