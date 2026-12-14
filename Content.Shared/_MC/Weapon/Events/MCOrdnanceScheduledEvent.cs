using Robust.Shared.Map;

namespace Content.Shared._MC.Weapon.Events;

/// <summary>
/// Reports a pending impact to subscribers on the ammunition entity.
/// </summary>
[ByRefEvent]
public readonly record struct MCOrdnanceScheduledEvent(EntityUid Flight, EntityCoordinates Target, TimeSpan ImpactAt);
