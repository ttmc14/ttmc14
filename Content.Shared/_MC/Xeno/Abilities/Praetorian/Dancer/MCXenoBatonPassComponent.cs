using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Praetorian.Dancer;

/// <summary>
/// Stores the temporary movement boost received from a hive ally's Baton Pass.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCXenoDancerSystem))]
public sealed partial class MCXenoBatonPassComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public float Multiplier = 1f;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan ExpiresAt;
}
