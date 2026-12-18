namespace Content.Shared.Damage;

/// <summary>
/// Raised on the origin before victim-side handlers run for a confirmed increase in damage.
/// </summary>
[ByRefEvent]
public readonly record struct DamageInflictedEvent(EntityUid Victim, DamageSpecifier Delta, EntityUid? Tool);
