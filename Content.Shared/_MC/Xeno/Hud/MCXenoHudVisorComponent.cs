using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Hud;

/// <summary>
/// Allows the wearer of these glasses to see xenomorph status bars.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoHudVisorSystem))]
public sealed partial class MCXenoHudVisorComponent : Component;
