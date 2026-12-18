using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Ravager.Deathmark;

/// <summary>
/// Counts the Bloodthirster's melee damage during an active Deathmark.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCXenoDeathmarkSystem))]
public sealed partial class MCXenoDeathmarkComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public bool Active;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Action;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan ExpiresAt;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextMessage;

    [ViewVariables(VVAccess.ReadWrite)]
    public float Damage;
}
