using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Praetorian.Dancer;

/// <summary>
/// Lets a dodging Dancer pass through mobs and strike each hostile mob it passes once.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoDancerSystem))]
public sealed partial class MCXenoDancerDodgeComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan ExpiresAt;

    [ViewVariables(VVAccess.ReadWrite)]
    public HashSet<EntityUid> Struck = [];
}
