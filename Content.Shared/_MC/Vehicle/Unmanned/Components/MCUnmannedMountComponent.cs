using Content.Shared.Tools;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared._MC.Vehicle.Unmanned.Components;

/// <summary>
/// Provides independently configurable single-item mounts for a vehicle.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true)]
[Access(typeof(MCUnmannedMountSystem), Other = AccessPermissions.Read)]
public sealed partial class MCUnmannedMountComponent : Component
{
    [DataField(required: true)]
    public Dictionary<string, MCUnmannedMountSlot> Slots = new();

    [AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<string, MCUnmannedMountOverlay> Overlays = new();

    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<EntityUid, List<EntityUid>> GrantedActions = new();

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? SelectedWeapon;
}

/// <summary>
/// The sprite and tint displayed on a mount while its module is fitted.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct MCUnmannedMountOverlay(SpriteSpecifier.Rsi Sprite, Color Color);

/// <summary>
/// Configures compatibility, servicing and optional behaviors for one vehicle mount.
/// </summary>
[DataDefinition]
public sealed partial class MCUnmannedMountSlot
{
    [DataField(required: true)]
    public HashSet<string> Interfaces = new();

    [DataField]
    public LocId? Name;

    [DataField]
    public EntProtoId? StartingModule;

    [DataField]
    public string? Layer;

    [DataField]
    public ProtoId<ToolQualityPrototype>? RemovalTool;

    [DataField]
    public float ServiceDelay = 3f;

    [DataField]
    public float ServiceDistance = 1.5f;

    [DataField]
    public EntProtoId? SelectWeaponAction;

    [DataField]
    public bool FireControl;
}
