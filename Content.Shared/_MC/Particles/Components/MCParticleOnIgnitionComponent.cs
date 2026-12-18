using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Particles.Components;

/// <summary>
/// Configures a particle emitter for the time an item is lit.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCEnvironmentalParticleSystem))]
public sealed partial class MCParticleOnIgnitionComponent : Component
{
    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Effect;
}
