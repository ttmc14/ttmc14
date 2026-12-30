using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Abilities.Drone.AcidicSalve;

/// <summary>
/// Configures the cast and the Saving Grace effect for a drone's salve.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCXenoAcidicSlaveSystem))]
public sealed partial class MCXenoAcidicSalveComponent : Component
{
    [DataField, AutoNetworkedField]
    public TimeSpan Delay = TimeSpan.FromSeconds(1);

    [DataField, AutoNetworkedField]
    public int Range = 1;

    /// <summary>
    /// Skips the windup when the recipient is the caster's linked partner.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool SavingGrace;

    [DataField, AutoNetworkedField]
    public EntProtoId EffectProtoId = "RMCEffectHealHealer";

    [DataField, AutoNetworkedField]
    public SoundSpecifier? Sound = new SoundPathSpecifier("/Audio/_MC/Voice/drool1.ogg");
}
