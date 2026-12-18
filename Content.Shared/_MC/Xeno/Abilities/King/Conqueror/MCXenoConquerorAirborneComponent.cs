using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.King.Conqueror;

/// <summary>
/// Lets an uppercut victim pass through mobs until the landing.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoConquerorSystem))]
public sealed partial class MCXenoConquerorAirborneComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan LandAt;
}
