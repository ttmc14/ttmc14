using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Damage.Destruction;

/// <summary>
/// Defines the particles and optional sound played when an entity is destroyed.
/// </summary>
[Prototype("mcDestructionEffect")]
public sealed partial class MCDestructionEffectPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = null!;

    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Particle { get; private set; }

    [DataField]
    public float ParticleIntensity { get; private set; } = 1f;

    [DataField]
    public SoundSpecifier? Sound { get; private set; }
}
