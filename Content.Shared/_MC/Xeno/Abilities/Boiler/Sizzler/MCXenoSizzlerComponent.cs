using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Boiler.Sizzler;

/// <summary>
/// Stores whether the Sizzler has primed its next acid spit.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoSizzlerSystem))]
public sealed partial class MCXenoSizzlerComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan SmokeExpiresAt;
}
