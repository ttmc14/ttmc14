using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Boiler.Sizzler;

/// <summary>
/// Marks a Sizzler that is moving faster and burning targets with its slashes.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoSizzlerSystem))]
public sealed partial class MCXenoSteamRushComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan ExpiresAt;
}
