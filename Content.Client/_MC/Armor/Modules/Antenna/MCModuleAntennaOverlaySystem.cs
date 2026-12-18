using Robust.Client.Player;

namespace Content.Client._MC.Armor.Modules.Antenna;

/// <summary>
/// Registers the personal HM-9 supply marker overlay for the client world.
/// </summary>
public sealed partial class MCModuleAntennaOverlaySystem : OverlayEntitySystem<MCModuleAntennaOverlay>
{
    [Dependency] private IPlayerManager _player = null!;

    /// <inheritdoc/>
    public override MCModuleAntennaOverlay Overlay => new(EntityManager, _player);
}
