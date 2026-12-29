using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Vehicle.Unmanned.Events;

/// <summary>
/// Starts charging the vehicle's cloak or switches it off.
/// </summary>
public sealed partial class MCScoutCloakEvent : InstantActionEvent;

/// <summary>
/// Completes a stationary cloak activation.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class MCScoutCloakDoAfterEvent : SimpleDoAfterEvent;
