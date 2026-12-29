using Robust.Shared.Utility;

namespace Content.Shared._MC.WallOverlay;

public abstract class MCSharedWallOverlaySystem : EntitySystem
{
    /// <summary>
    /// Returns the sprite configured for this wall's marker.
    /// </summary>
    public SpriteSpecifier? GetMarker(Entity<MCWallOverlayComponent> wall) => wall.Comp.Sprite;
}
