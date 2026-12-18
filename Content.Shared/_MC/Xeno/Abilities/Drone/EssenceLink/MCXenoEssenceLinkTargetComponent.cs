using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Drone.EssenceLink;

/// <summary>
/// Identifies the drone providing an essence link to this hive member.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCXenoEssenceLinkSystem))]
public sealed partial class MCXenoEssenceLinkTargetComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public EntityUid Drone;
}
