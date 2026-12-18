using Content.Shared.Chemistry.Reagent;
using Content.Shared.Whitelist;
using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Vehicle.Ridden.Components;

/// <summary>
/// Stores the fuel and driving effects of a ridden vehicle.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
[Access(typeof(MCVehicleRiddenSystem))]
public sealed partial class MCVehicleRiddenComponent : Component
{
    [AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public bool Operated;

    [DataField, AutoNetworkedField]
    public float Fuel = 1000f;

    [DataField]
    public float FuelCost = 1f;

    [DataField]
    public float FuelMax = 1000f;

    /// <summary>
    /// Fuel yield multipliers for reagents the tank accepts.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<ReagentPrototype>, float> AllowedReagents = new()
    {
        ["WeldingFuel"] = 1f,
    };

    [DataField]
    public float FuelPerPour = 100f;

    [DataField]
    public float ReagentPerPour = 20f;

    [DataField]
    public float LowFuelFraction = 0.1f;

    [ViewVariables(VVAccess.ReadWrite)]
    public float PendingFuelUse;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextEmptyFuelWarning;

    [DataField]
    public EntityWhitelist? RefillWhitelist;

    [DataField]
    public int HandsRequired = 1;

    [DataField]
    public SoundSpecifier EffectSoundEngine = new SoundPathSpecifier("/Audio/_MC/Effects/Vehicles/carrev.ogg",
        new AudioParams
    {
        Volume = 5f,
    });

    [DataField]
    public TimeSpan EffectEngineSoundInterval = TimeSpan.FromSeconds(1.5f);

    [DataField]
    public SoundSpecifier? EffectSoundStartup;

    [DataField]
    public SoundSpecifier? EffectSoundIdle;

    [DataField]
    public SoundSpecifier? EffectSoundRefill;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? EffectSoundIdleEntity;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan EffectEngineSoundNext;

    [DataField]
    public ProtoId<MCParticleEffectPrototype>? DrivingEffect;

    [DataField]
    public TimeSpan DrivingEffectInterval = TimeSpan.FromSeconds(0.15);

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextDrivingEffect;
}
