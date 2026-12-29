using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Content.Shared.Movement.Systems;
using Robust.Shared.Analyzers;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Vehicle.Unmanned.Events;

/// <summary>
/// Starts arming the explosion supplied by an installed module.
/// </summary>
public sealed partial class MCUnmannedDetonateEvent : InstantActionEvent;

/// <summary>
/// Notifies the vehicle that an installed charge has started arming.
/// </summary>
[ByRefEvent]
public readonly record struct MCUnmannedDetonationStartedEvent;

/// <summary>
/// Lets an installed module modify the movement speed of its vehicle.
/// </summary>
[ByRefEvent]
public readonly record struct MCUnmannedModuleRefreshMovementEvent(
    EntityUid Vehicle,
    RefreshMovementSpeedModifiersEvent Modifiers);

/// <summary>
/// Completes or cancels the arming of an installed charge.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class MCUnmannedDetonateDoAfterEvent : SimpleDoAfterEvent;
