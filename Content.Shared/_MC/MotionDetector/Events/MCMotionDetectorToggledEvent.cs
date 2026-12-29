namespace Content.Shared._MC.MotionDetector.Events;

/// <summary>
/// Raised on a detector when a user switches it on or off.
/// </summary>
[ByRefEvent]
public readonly record struct MCMotionDetectorToggledEvent(EntityUid User, bool Enabled);
