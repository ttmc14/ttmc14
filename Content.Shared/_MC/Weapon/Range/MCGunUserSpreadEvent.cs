namespace Content.Shared._MC.Weapon.Range;

/// <summary>
/// Lets effects on the shooter modify the held weapon's spread.
/// </summary>
[ByRefEvent]
public record struct MCGunUserSpreadEvent(Angle MinAngle, Angle MaxAngle);
