using Robust.Shared.GameStates;

namespace Content.Shared._MC.Explosion.Components;

/// <summary>
/// Triggers the entity's configured explosive when destruction is confirmed.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class MCExplodeOnDestructionComponent : Component;
