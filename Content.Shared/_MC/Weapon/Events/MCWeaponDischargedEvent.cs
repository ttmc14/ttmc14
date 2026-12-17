using Robust.Shared.Map;

namespace Content.Shared._MC.Weapon.Events;

/// <summary>
/// Reports the origin and direction of a weapon's completed discharge.
/// </summary>
[ByRefEvent]
public readonly record struct MCWeaponDischargedEvent(MapCoordinates Origin, Angle Direction = default);
