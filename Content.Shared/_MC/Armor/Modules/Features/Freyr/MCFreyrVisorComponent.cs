using Robust.Shared.GameStates;

namespace Content.Shared._MC.Armor.Modules.Features.Freyr;

/// <summary>
/// Marks a helmet fitted with a Freyr anti-blur visor.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCFreyrVisorSystem))]
public sealed partial class MCFreyrVisorComponent : Component;
