using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.General.AcidSpray;

/// <summary>
/// Tracks the target's shared damage interval across acid spray pools.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
[Access(typeof(MCXenoAcidSpraySystem))]
public sealed partial class MCXenoAcidSprayExposureComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), AutoPausedField]
    public TimeSpan NextHit;
}
