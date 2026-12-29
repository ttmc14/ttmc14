namespace Content.Shared._MC.MarkerEye.Events;

/// <summary>
/// Notifies the controlled entity when a player takes or releases remote control.
/// </summary>
[ByRefEvent]
public readonly record struct MCMarkerEyeControlChangedEvent(EntityUid Operator, bool Active);
