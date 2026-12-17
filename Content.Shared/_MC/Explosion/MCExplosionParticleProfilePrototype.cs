using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Explosion;

/// <summary>
/// Defines the particle layers used for different blast sizes and surfaces.
/// </summary>
[Prototype("mcExplosionParticleProfile")]
public sealed partial class MCExplosionParticleProfilePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = null!;

    [DataField(required: true)]
    public Dictionary<MCExplosionSurface, MCExplosionParticleSet> Surfaces { get; private set; } = [];
}
