using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Explosion;

/// <summary>
/// Plays a terrain-specific particle burst at an aircraft cannon impact.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCExplosionSourceSystem))]
public sealed partial class MCStrafeImpactComponent : Component
{
    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Impact;

    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Dust;

    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Water;

    [DataField]
    public Color DustTint = Color.White;
}
