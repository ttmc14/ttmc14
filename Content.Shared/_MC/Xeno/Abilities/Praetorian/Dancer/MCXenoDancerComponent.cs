using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Praetorian.Dancer;

/// <summary>
/// Gives a Praetorian the Dancer's melee and mobility abilities.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoDancerSystem))]
public sealed partial class MCXenoDancerComponent : Component;
