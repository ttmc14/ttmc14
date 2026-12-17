namespace Content.Shared.Mind;

/// <summary>
/// Raised on an entity before it is offered as a player role or receives a mind.
/// </summary>
[ByRefEvent]
public record struct MindControlAttemptEvent
{
    public bool Cancelled;
}
