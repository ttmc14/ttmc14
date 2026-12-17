using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Explosion;

/// <summary>
/// Collects directional effects before the source of an explosion is deleted.
/// </summary>
[ByRefEvent]
public record struct MCExplosionVisualPreparingEvent(MCExplosionDirectionalVisual? Directional);

/// <summary>
/// Carries the source's directional visual after the source entity has been deleted.
/// </summary>
public readonly record struct MCExplosionDirectionalVisual(
    ProtoId<MCParticleEffectPrototype> Effect,
    Angle Direction,
    int RadialMinimumRadius);
