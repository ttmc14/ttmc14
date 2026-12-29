using Content.Shared._RMC14.Stealth;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.Stealth;

/// <summary>
/// Tracks the visual and gameplay components owned by a full-invisibility effect.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCFullInvisibilitySystem))]
public sealed partial class MCFullInvisibilityComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityActiveInvisibleComponent? Active;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityTurnInvisibleComponent? Visuals;
}
