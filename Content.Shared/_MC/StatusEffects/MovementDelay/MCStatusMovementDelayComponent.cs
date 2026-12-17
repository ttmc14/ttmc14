using Robust.Shared.GameStates;

namespace Content.Shared._MC.StatusEffects.MovementDelay;

/// <summary>
/// Adds movement delay while the status effect is active.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCStatusMovementDelaySystem))]
public sealed partial class MCStatusMovementDelayComponent : Component
{
    [DataField]
    public float Delay;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool Removing;
}
