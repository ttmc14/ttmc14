using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Vehicle.Damage;

/// <summary>
/// Makes a vehicle emit light or heavy damage smoke according to its current damage.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCVehicleDamageParticleSystem))]
public sealed partial class MCParticleVehicleDamageComponent : Component
{
    [DataField(required: true)]
    public float MaximumDamage;

    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> LightSmoke;

    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> HeavySmoke;

    [DataField]
    public float LightThreshold = 0.42f;

    [DataField]
    public float HeavyThreshold = 0.72f;
}
