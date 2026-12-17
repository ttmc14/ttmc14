namespace Content.Client._MC.Weapons.Range.Aimed;

/// <summary>
/// Registers the aimed fire overlay for the lifetime of the client world.
/// </summary>
public sealed class MCAimedShootOverlaySystem : OverlayEntitySystem<MCAimedShootOverlay>
{
    /// <inheritdoc/>
    public override MCAimedShootOverlay Overlay => new();
}
