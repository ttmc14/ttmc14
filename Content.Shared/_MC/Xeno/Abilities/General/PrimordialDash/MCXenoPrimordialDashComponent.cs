using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Xeno.Abilities.General.PrimordialDash;

/// <summary>
/// Tracks the charge and recast window for Acid Dash or Acidic Missile.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCXenoPrimordialDashSystem))]
public sealed partial class MCXenoPrimordialDashComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public MCXenoPrimordialDashPhase Phase;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public int Level;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Action;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan Next;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityCoordinates? LastTile;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityCoordinates? LastPosition;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool Hit;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool Recast;
}

[Serializable, NetSerializable]
public enum MCXenoPrimordialDashPhase : byte
{
    Idle,
    Dashing,
    WaitingForRecast,
    Charging,
    Missile,
}
