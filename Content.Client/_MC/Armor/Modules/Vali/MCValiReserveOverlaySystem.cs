namespace Content.Client._MC.Armor.Modules.Vali;

/// <summary>
/// Registers the Vali reserve overlay for the lifetime of the client world.
/// </summary>
public sealed class MCValiReserveOverlaySystem : OverlayEntitySystem<MCValiReserveOverlay>
{
    /// <inheritdoc/>
    public override MCValiReserveOverlay Overlay => new();
}
