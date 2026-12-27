namespace Content.Shared._MC.MotionDetector.Events;

/// <summary>
/// Raised on a sensor after its operator changes or the sensor is turned off.
/// </summary>
[ByRefEvent]
public readonly record struct MCMotionDetectorOperatorChangedEvent(EntityUid? Operator);
