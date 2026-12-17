using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Damage.Blood;

/// <summary>
/// Supplies the colors and cooldown for cosmetic blood droplets and gib mist.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCBloodParticleSystem))]
public sealed partial class MCParticleBloodComponent : Component
{
    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Spray;

    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> GibMist;

    [DataField]
    public Color Color = Color.White;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextSpray;
}
