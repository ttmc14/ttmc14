using System.Numerics;
using Content.Shared._MC.Armor.Modules.Features.Thor;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;

namespace Content.Client._MC.Armor.Modules.Thor;

public sealed class MCModuleThorVisualsSystem : EntitySystem
{
    private const string ShieldLayer = "mc-thor-armor-lock";

    private static readonly PrototypeLayerData Shield = new()
    {
        Shader = "MCThorArmorLock",
        Scale = new Vector2(1.45f * EyeManager.PixelsPerMeter),
        RenderingStrategy = LayerRenderingStrategy.NoRotation,
        Visible = true,
    };

    [Dependency] private readonly SpriteSystem _sprite = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCModuleThorLockedComponent, ComponentInit>(OnStarted);
        SubscribeLocalEvent<MCModuleThorLockedComponent, ComponentShutdown>(OnStopped);
    }

    private void OnStarted(Entity<MCModuleThorLockedComponent> ent, ref ComponentInit args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var index = _sprite.LayerMapReserve((ent.Owner, sprite), ShieldLayer);
        _sprite.LayerSetTexture((ent.Owner, sprite), index, Texture.White);
        _sprite.LayerSetData((ent.Owner, sprite), index, Shield);
    }

    private void OnStopped(Entity<MCModuleThorLockedComponent> ent, ref ComponentShutdown args)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
        {
            _sprite.RemoveLayer((ent.Owner, sprite), ShieldLayer, logMissing: false);
        }
    }
}
