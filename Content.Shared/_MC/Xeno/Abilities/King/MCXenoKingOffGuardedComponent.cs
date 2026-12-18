using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.King;

/// <summary>
/// Increases the spread of weapons held by a victim of Off-Guard.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoKingEffectsSystem))]
public sealed partial class MCXenoKingOffGuardedComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan ExpiresAt;
}
