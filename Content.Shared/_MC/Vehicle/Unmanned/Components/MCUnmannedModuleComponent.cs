using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._MC.Vehicle.Unmanned.Components;

/// <summary>
/// Describes how an item fits a vehicle mount and which actions it supplies while installed.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCUnmannedMountSystem), Other = AccessPermissions.Read)]
public sealed partial class MCUnmannedModuleComponent : Component
{
    [DataField(required: true)]
    public string Interface = string.Empty;

    [DataField]
    public SpriteSpecifier.Rsi? Overlay;

    [DataField]
    public Color OverlayColor = Color.White;

    [DataField]
    public List<EntProtoId> Actions = new();
}
