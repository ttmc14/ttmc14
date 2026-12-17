using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Shuttles.Landing;

/// <summary>
/// Configures a looping particle effect for a dropship destination during approach.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCDropshipLandingParticleSystem))]
public sealed partial class MCDropshipLandingParticlesComponent : Component
{
    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Effect;
}
