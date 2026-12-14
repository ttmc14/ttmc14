using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Weapons.Ordnance;

/// <summary>
/// Stores a scheduled particle effect on the entity that owns the flight.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCOrdnanceParticleSystem))]
public sealed partial class MCParticleFlightComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public ProtoId<MCParticleEffectPrototype> Effect;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityCoordinates Target;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan? PlayAt;
}
