namespace Content.Client._MC.Xeno.Abilities;

/// <summary>
/// Registers the targeting overlay while the client world is active.
/// </summary>
public sealed class MCXenoAbilityPreviewSystem : OverlayEntitySystem<MCXenoAbilityPreviewOverlay>
{
    /// <inheritdoc/>
    public override MCXenoAbilityPreviewOverlay Overlay => new();
}
