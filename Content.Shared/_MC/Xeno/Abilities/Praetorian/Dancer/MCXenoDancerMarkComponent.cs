using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Praetorian.Dancer;

/// <summary>
/// Marks a target for the Dancer's follow-up strikes.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoDancerSystem))]
public sealed partial class MCXenoDancerMarkComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan ExpiresAt;
}
