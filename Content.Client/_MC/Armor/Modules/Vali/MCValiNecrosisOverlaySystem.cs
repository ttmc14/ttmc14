using Content.Shared._MC.Armor.Modules.Features.Vali.Components;

namespace Content.Client._MC.Armor.Modules.Vali;

/// <summary>
/// Registers the Vali necrosis overlay for the client world.
/// </summary>
public sealed class MCValiNecrosisOverlaySystem : OverlayEntitySystem<MCValiNecrosisOverlay>
{
    private MCValiNecrosisOverlay? _overlay;

    /// <inheritdoc/>
    public override MCValiNecrosisOverlay Overlay => _overlay ??= new MCValiNecrosisOverlay();

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCValiNecrosisEffectComponent, ComponentShutdown>(OnNecrosisRemoved);
    }

    /// <inheritdoc/>
    public override void Shutdown()
    {
        base.Shutdown();
        _overlay?.Dispose();
        _overlay = null;
    }

    private void OnNecrosisRemoved(Entity<MCValiNecrosisEffectComponent> entity, ref ComponentShutdown args)
    {
        _overlay?.StartFade(entity, entity.Comp.StartedAt);
    }
}
