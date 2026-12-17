using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Particles.Prototypes;

/// <summary>
/// Defines the independent layers emitted by a single cosmetic effect.
/// </summary>
[Prototype("mcParticleEffect")]
public sealed partial class MCParticleEffectPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = null!;

    [DataField(required: true)]
    public List<MCParticleLayer> Layers { get; private set; } = [];

    [DataField]
    public float MaxTrailGap { get; private set; } = 4f;
}
