using Content.Shared._MC._Config;
using Content.Shared._MC.WallOverlay;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;

namespace Content.Client._MC.WallOverlay;

public sealed partial class MCWallOverlaySystem : MCSharedWallOverlaySystem
{
    [Dependency] private IConfigurationManager _configuration = null!;
    [Dependency] private IOverlayManager _overlays = null!;

    private MCWallMarkerOverlay _overlay = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        _overlay = new MCWallMarkerOverlay();
        _configuration.OnValueChanged(MCConfigVars.ShowWallMarkers, OnSettingChanged, invokeImmediately: true);
    }

    /// <inheritdoc/>
    public override void Shutdown()
    {
        _configuration.UnsubValueChanged(MCConfigVars.ShowWallMarkers, OnSettingChanged);
        _overlays.RemoveOverlay<MCWallMarkerOverlay>();
    }

    private void OnSettingChanged(bool enabled)
    {
        if (!enabled)
        {
            _overlays.RemoveOverlay(_overlay);
            return;
        }

        if (!_overlays.HasOverlay<MCWallMarkerOverlay>())
            _overlays.AddOverlay(_overlay);
    }
}
