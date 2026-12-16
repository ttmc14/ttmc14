namespace Content.Shared._MC.Armor.Modules.Features.Vali.Events;

/// <summary>
/// Raised on the module before the active boost samples reagents from the wearer.
/// </summary>
[ByRefEvent]
public readonly record struct MCValiBoostStartingEvent(EntityUid User);

/// <summary>
/// Raised on the module when the wearer requests its settings.
/// </summary>
[ByRefEvent]
public readonly record struct MCValiSettingsRequestedEvent(EntityUid User);

/// <summary>
/// Raised on the module when the previous wearer loses access to it.
/// </summary>
[ByRefEvent]
public readonly record struct MCValiSettingsClosedEvent(EntityUid User);
