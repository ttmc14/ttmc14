using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.General.Corrosion;

/// <summary>
/// Allows a xenomorph to apply corrosive acid to eligible objects.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoCorrosionSystem))]
public sealed partial class MCXenoCorrosionComponent : Component;
