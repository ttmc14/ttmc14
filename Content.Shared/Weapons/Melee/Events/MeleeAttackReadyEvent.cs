using Robust.Shared.Map;

namespace Content.Shared.Weapons.Melee.Events;

/// <summary>
/// Raised on the weapon once an attack is accepted and before resolving its range and hits.
/// </summary>
[ByRefEvent]
public record struct MeleeAttackReadyEvent(
    EntityUid User,
    EntityUid? Target,
    EntityCoordinates Aim,
    bool Heavy,
    EntityUid? AdditionalTarget = null);
