using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Weapons.Range.Effects;

/// <summary>
/// Adds a configurable particle effect when the weapon's muzzle flash is shown.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCMuzzleParticleSystem))]
public sealed partial class MCParticleOnMuzzleComponent : Component
{
    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Effect;
}
