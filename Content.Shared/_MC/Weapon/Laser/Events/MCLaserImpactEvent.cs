using System.Numerics;

namespace Content.Shared._MC.Weapon.Laser.Events;

/// <summary>
/// Raised on the server at the beam's first impact. A target can retain the projectile for later release.
/// </summary>
[ByRefEvent]
public record struct MCLaserImpactEvent(EntityUid Projectile, Vector2 Direction, float RemainingRange)
{
    public bool Captured;
}
