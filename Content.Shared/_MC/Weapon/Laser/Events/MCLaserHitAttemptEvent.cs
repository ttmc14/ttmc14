namespace Content.Shared._MC.Weapon.Laser.Events;

/// <summary>
/// Raised on a target the beam would hit. Evading the beam lets it continue to the next target.
/// </summary>
[ByRefEvent]
public record struct MCLaserHitAttemptEvent(EntityUid Projectile)
{
    public bool Evaded;
}
