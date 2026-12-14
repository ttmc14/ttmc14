using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Weapons.Range.Effects;

/// <summary>
/// Plays particles when a weapon reports a completed discharge.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCWeaponParticleSystem))]
public sealed partial class MCParticleOnDischargeComponent : Component
{
    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Effect;

    [DataField]
    public float ForwardOffset;
}
