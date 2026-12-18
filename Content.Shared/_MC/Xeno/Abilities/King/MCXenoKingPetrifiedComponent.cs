using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.King;

/// <summary>
/// Immobilizes a target and makes it briefly immune to damage.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoKingEffectsSystem))]
public sealed partial class MCXenoKingPetrifiedComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan ExpiresAt;
}
