using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Constructions.ResinTrap;

/// <summary>
/// Marks a living facehugger that fits in a resin trap.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoResinTrapSystem))]
public sealed partial class MCXenoResinTrapPassengerComponent : Component;
