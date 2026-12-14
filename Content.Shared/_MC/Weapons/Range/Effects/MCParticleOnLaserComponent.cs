using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Weapons.Range.Effects;

/// <summary>
/// Adds muzzle and impact particles to a laser and defines their tint.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCWeaponParticleSystem))]
public sealed partial class MCParticleOnLaserComponent : Component
{
    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Muzzle;

    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Impact;

    [DataField]
    public Color Tint = Color.White;
}
