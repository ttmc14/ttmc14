using Robust.Shared.GameStates;
using Robust.Shared.Utility;

namespace Content.Shared._MC.WallOverlay;

/// <summary>
/// Configures the optional marker drawn over this wall.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCSharedWallOverlaySystem))]
public sealed partial class MCWallOverlayComponent : Component
{
    [DataField, AutoNetworkedField]
    public SpriteSpecifier? Sprite;
}
