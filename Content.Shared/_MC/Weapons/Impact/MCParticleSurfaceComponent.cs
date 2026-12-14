using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Weapons.Impact;

/// <summary>
/// Defines how a solid surface sheds fragments on impact and destruction.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCImpactParticleSystem))]
public sealed partial class MCParticleSurfaceComponent : Component
{
    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Impact;

    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Destruction;

    [DataField]
    public Color Tint = Color.White;
}
