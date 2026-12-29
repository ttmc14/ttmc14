using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Vehicle.Driving.Components;

/// <summary>
/// Configures optional start, idle and movement effects for an operated vehicle.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCVehicleDrivingEffectsSystem))]
public sealed partial class MCVehicleDrivingEffectsComponent : Component
{
    [DataField]
    public SoundSpecifier? StartSound;

    [DataField]
    public SoundSpecifier? IdleSound;

    [DataField]
    public SoundSpecifier? MovementSound;

    [DataField]
    public TimeSpan MovementSoundInterval = TimeSpan.FromSeconds(1.5);

    [DataField]
    public ProtoId<MCParticleEffectPrototype>? MovementParticles;

    [DataField]
    public TimeSpan ParticleInterval = TimeSpan.FromSeconds(0.15);

    [DataField]
    public float MaxMoveDistance = 1f;

    [DataField]
    public bool SuppressMovementEffectsWhenInvisible;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool Active;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? IdleStream;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextSound;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextParticles;
}
