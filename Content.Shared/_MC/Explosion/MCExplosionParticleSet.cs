using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Explosion;

/// <summary>
/// Defines the wave and ordered epicenter effects for one surface.
/// </summary>
[DataDefinition]
public readonly partial record struct MCExplosionParticleSet()
{
    [DataField]
    public ProtoId<MCParticleEffectPrototype>? Wave { get; init; }

    [DataField]
    public MCExplosionParticleRule[] Effects { get; init; } = [];
}
