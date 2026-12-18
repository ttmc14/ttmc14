using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Praetorian.Oppressor;

/// <summary>
/// Stores the item the Oppressor has grabbed and permits one step before it is dropped.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCXenoOppressorThrowSystem))]
public sealed partial class MCXenoOppressorThrowComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public EntityUid? Held;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Action;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool Stepped;
}
