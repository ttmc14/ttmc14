using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Drone.AcidicSalve;

/// <summary>
/// Keeps a linked salve's regeneration running on the recipient after the initial heal.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoAcidicSlaveSystem))]
public sealed partial class MCXenoSalveRegenComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextPulse;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan Expires;
}
