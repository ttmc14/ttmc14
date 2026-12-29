namespace Content.Shared._MC.MarkerEye.Events;

/// <summary>
/// Requests that the target release its current remote operator.
/// </summary>
[ByRefEvent]
public readonly record struct MCMarkerEyeEndControlEvent;
