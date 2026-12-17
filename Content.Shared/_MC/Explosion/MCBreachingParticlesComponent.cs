using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Explosion;

/// <summary>
/// Remembers which way a charge was placed so its blast can fan out from the far side.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCExplosionSourceSystem))]
public sealed partial class MCBreachingParticlesComponent : Component
{
    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Effect;

    [DataField]
    public int RadialMinimumRadius = 5;

    [ViewVariables(VVAccess.ReadWrite)]
    public Angle? Direction;
}
