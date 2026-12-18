using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Constructions.ResinTrap;

/// <summary>
/// Lets its owner build an empty resin trap on weeds.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoResinTrapSystem))]
public sealed partial class MCXenoResinTrapBuilderComponent : Component;
