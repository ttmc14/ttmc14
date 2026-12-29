using Content.Shared.Actions;

namespace Content.Shared._MC.Vehicle.Unmanned.Events;

/// <summary>
/// Releases control of an unmanned vehicle and returns the player to their body.
/// </summary>
public sealed partial class MCUnmannedLeaveEvent : InstantActionEvent;
