namespace Content.Shared._MC.Xeno.Abilities.Gorger;

/// <summary>
/// Raised on a living target when a Gorger finishes drawing its blood.
/// </summary>
[ByRefEvent]
public readonly record struct MCGorgerFeedEvent(EntityUid Gorger);
