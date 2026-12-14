using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Particles;

/// <summary>
/// Contains the parameters for emitting a transient particle effect.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct MCParticleBurst(
    ProtoId<MCParticleEffectPrototype> Effect,
    MapCoordinates Position,
    Angle Direction,
    Color Tint,
    float Intensity);
