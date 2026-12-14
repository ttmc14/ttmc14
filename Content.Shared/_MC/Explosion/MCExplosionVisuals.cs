using Content.Shared.Explosion;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Explosion;

/// <summary>
/// Identifies the explosion types that use the MC presentation.
/// </summary>
public static class MCExplosionVisuals
{
    /// <summary>
    /// Returns whether the explosion type uses the MC light, debris, and scorch effects.
    /// </summary>
    public static bool HasParticleProfile(IPrototypeManager prototypes, string explosionType) =>
        prototypes.TryIndex<ExplosionPrototype>(explosionType, out var explosion) && explosion.ParticleProfile.HasValue;
}
