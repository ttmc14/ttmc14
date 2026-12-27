namespace Content.Shared._MC.MotionDetector.Events;

/// <summary>
/// A completed scan found hostile contacts or decoys that mimic them.
/// </summary>
[ByRefEvent]
public readonly record struct MCMotionDetectorHostileDetectedEvent(EntityUid Operator, bool DecoysOnly);
