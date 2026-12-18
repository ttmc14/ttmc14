using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Construction.Eggs;

/// <summary>
/// Enables laying the Queen's regenerating hive eggs.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoEggSystem))]
public sealed partial class MCXenoRoyalEggLayerComponent : Component;
