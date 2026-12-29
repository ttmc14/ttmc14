using Content.Shared._MC.Vehicle.Unmanned;
using Content.Shared._MC.Vehicle.Unmanned.Components;
using Robust.Client.GameObjects;
using Robust.Shared.Analyzers;
using Robust.Shared.GameStates;

namespace Content.Client._MC.Vehicle.Unmanned;

/// <summary>
/// Shows each installed module on its mount's configured sprite layer.
/// </summary>
public sealed partial class MCUnmannedMountVisualizerSystem : EntitySystem
{
    [Dependency] private MCUnmannedMountSystem _mounts = null!;
    [Dependency] private SpriteSystem _sprites = null!;

    [SubscribeLocalEvent]
    private void OnState(Entity<MCUnmannedMountComponent> vehicle, ref AfterAutoHandleStateEvent args)
    {
        foreach (var (id, config) in vehicle.Comp.Slots)
        {
            if (config.Layer is not { } key ||
                !_sprites.LayerMapTryGet(vehicle.Owner, key, out var layer, logMissing: false))
                continue;

            var overlay = _mounts.GetOverlay(vehicle, id);
            if (overlay is { } visual)
            {
                _sprites.LayerSetRsi(vehicle.Owner, layer, visual.Sprite.RsiPath, visual.Sprite.RsiState);
                _sprites.LayerSetColor(vehicle.Owner, layer, visual.Color);
            }

            _sprites.LayerSetVisible(vehicle.Owner, layer, overlay is not null);
        }
    }
}
