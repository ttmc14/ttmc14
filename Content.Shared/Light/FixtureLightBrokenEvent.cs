namespace Content.Shared.Light;

/// <summary>
/// Raised on a light fixture after its bulb or built-in light breaks, carrying its color.
/// </summary>
[ByRefEvent]
public readonly record struct FixtureLightBrokenEvent(Color Color);
