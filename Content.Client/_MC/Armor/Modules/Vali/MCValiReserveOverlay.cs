using System.Numerics;
using Content.Shared._MC.Armor.Modules.Features.Vali.Components;
using Content.Shared._RMC14.Stealth;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client._MC.Armor.Modules.Vali;

/// <summary>
/// Renders a green-blood gauge beside each visible wearer of a Vali module.
/// </summary>
public sealed class MCValiReserveOverlay : Overlay
{
    private static readonly SpriteSpecifier.Rsi Icon = new(
        new ResPath("/Textures/_MC/Interface/Hud/vali_reserve.rsi"), "chemsuit_vis");
    private static readonly ProtoId<ShaderPrototype> Shaded = "shaded";

    [Dependency] private readonly IEntityManager _entities = null!;
    [Dependency] private readonly IPrototypeManager _prototypes = null!;

    private readonly ContainerSystem _containers;
    private readonly SharedTransformSystem _transform;
    private readonly EntityQuery<TransformComponent> _transforms;
    private readonly EntityQuery<EntityActiveInvisibleComponent> _invisible;
    private readonly Texture _texture;
    private readonly Vector2 _size;
    private readonly ShaderInstance _shader;

    /// <inheritdoc/>
    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    /// <summary>
    /// Loads the reserve icon and prepares queries for visible wearers.
    /// </summary>
    public MCValiReserveOverlay()
    {
        IoCManager.InjectDependencies(this);

        _containers = _entities.System<ContainerSystem>();
        _transform = _entities.System<SharedTransformSystem>();
        _transforms = _entities.GetEntityQuery<TransformComponent>();
        _invisible = _entities.GetEntityQuery<EntityActiveInvisibleComponent>();
        _shader = _prototypes.Index(Shaded).Instance();

        _texture = _entities.System<SpriteSystem>().Frame0(Icon);
        _size = _texture.Size / (float) EyeManager.PixelsPerMeter;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var rotation = -(args.Viewport.Eye?.Rotation ?? Angle.Zero);
        var handle = args.WorldHandle;
        var query = _entities.AllEntityQueryEnumerator<MCValiWearerComponent, SpriteComponent, TransformComponent>();
        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(_shader);

        while (query.MoveNext(out var uid, out var reserve, out var sprite, out var transform))
        {
            if (reserve.Fill <= 0 || transform.MapID != args.MapId || !sprite.Visible || _invisible.HasComp(uid))
                continue;

            var center = _transform.GetWorldPosition(transform, _transforms);
            var bounds = Box2.FromDimensions(center - _size / 2, _size);
            var quad = new Box2Rotated(bounds, rotation, center);
            if (!quad.CalcBoundingBox().Intersects(args.WorldAABB) || _containers.IsEntityOrParentInContainer(uid))
                continue;

            handle.DrawTextureRect(_texture, quad, Color.White.WithAlpha(reserve.Fill));
        }

        handle.UseShader(null);
    }
}
