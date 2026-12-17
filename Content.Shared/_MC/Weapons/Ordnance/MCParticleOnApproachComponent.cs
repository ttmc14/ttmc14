using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Weapons.Ordnance;

/// <summary>
/// Configures a particle effect to play before the ammunition's scheduled impact.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCOrdnanceParticleSystem))]
public sealed partial class MCParticleOnApproachComponent : Component
{
    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Effect;

    [DataField(required: true)]
    public TimeSpan LeadTime;
}
