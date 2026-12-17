using System.Numerics;
using Content.Shared._MC.Weapons.Range.Aimed;
using Content.Shared._RMC14.Marines;
using Content.Shared._RMC14.Stealth;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.Hands.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client._MC.Weapons.Range.Aimed;

/// <summary>
/// Shows the aimed fire icon on visible marines when the viewer is not a xenomorph.
/// </summary>
public sealed class MCAimedShootOverlay : Overlay
{
    private static readonly SpriteSpecifier.Rsi Icon = new(
        new ResPath("/Textures/_MC/Interface/Hud/aim_mode.rsi"), "aim_mode");
    private static readonly ProtoId<ShaderPrototype> Shaded = "shaded";

    [Dependency] private readonly IEntityManager _entities = null!;
    [Dependency] private readonly IPlayerManager _player = null!;
    [Dependency] private readonly IPrototypeManager _prototypes = null!;

    private readonly MCAimedShootSystem _aimedShoot;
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
    /// Loads the aimed fire icon and prepares queries for visible marines.
    /// </summary>
    public MCAimedShootOverlay()
    {
        IoCManager.InjectDependencies(this);

        _aimedShoot = _entities.System<MCAimedShootSystem>();
        _containers = _entities.System<ContainerSystem>();
        _transform = _entities.System<SharedTransformSystem>();
        _transforms = _entities.GetEntityQuery<TransformComponent>();
        _invisible = _entities.GetEntityQuery<EntityActiveInvisibleComponent>();
        _texture = _entities.System<SpriteSystem>().Frame0(Icon);
        _size = _texture.Size / (float) EyeManager.PixelsPerMeter;
        _shader = _prototypes.Index(Shaded).Instance();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (_player.LocalEntity is not { } viewer || _entities.HasComponent<XenoComponent>(viewer))
            return;

        var rotation = -(args.Viewport.Eye?.Rotation ?? Angle.Zero);
        var handle = args.WorldHandle;
        var query = _entities.AllEntityQueryEnumerator<
            MarineComponent, HandsComponent, SpriteComponent, TransformComponent>();

        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(_shader);

        while (query.MoveNext(out var uid, out _, out var hands, out var sprite, out var transform))
        {
            if (transform.MapID != args.MapId || !sprite.Visible || _invisible.HasComp(uid))
                continue;

            var center = _transform.GetWorldPosition(transform, _transforms);
            var bounds = Box2.FromDimensions(center - _size / 2, _size);
            var quad = new Box2Rotated(bounds, rotation, center);
            if (!quad.CalcBoundingBox().Intersects(args.WorldAABB) ||
                _containers.IsEntityOrParentInContainer(uid) ||
                !_aimedShoot.HasActiveAimedWeapon((uid, hands)))
            {
                continue;
            }

            handle.DrawTextureRect(_texture, quad);
        }

        handle.UseShader(null);
    }
}
