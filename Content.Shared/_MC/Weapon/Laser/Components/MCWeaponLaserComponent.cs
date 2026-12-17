using Content.Shared._MC.Weapon.Laser.Systems;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.Weapon.Laser.Components;

/// <summary>
/// Tracks the laser's cell slot, firing modes and available shots.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true, fieldDeltas: true)]
[Access(typeof(MCWeaponLaserSystem))]
public sealed partial class MCWeaponLaserComponent : Component
{
    [DataField, AutoNetworkedField]
    public string ContainerId = "gun_magazine";

    [DataField, AutoNetworkedField]
    public MCWeaponLaserFireMode? Mode;

    [DataField]
    public string StartingMode = "Standard";

    [DataField]
    public Dictionary<string, MCWeaponLaserFireMode> Modes = [];

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public int Shots;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public int Capacity;
}
