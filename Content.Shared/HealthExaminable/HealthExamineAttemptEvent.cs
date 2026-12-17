namespace Content.Shared.HealthExaminable;

/// <summary>
/// Raised on the target of a visual health check before revealing their condition to the observer.
/// </summary>
[ByRefEvent]
public record struct HealthExamineAttemptEvent(EntityUid Observer, bool Cancelled = false);
