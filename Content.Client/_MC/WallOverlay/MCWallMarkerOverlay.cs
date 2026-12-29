using System.Numerics;
using Content.Shared._MC.WallOverlay;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;

namespace Content.Client._MC.WallOverlay;

public sealed partial class MCWallMarkerOverlay : Overlay
{
    [Dependency] private IEntityManager _entityManager = null!;

    private readonly HashSet<Entity<MCWallOverlayComponent>> _walls = [];

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    private readonly SpriteSystem _sprite;
    private readonly TransformSystem _transform;
    private readonly MCWallOverlaySystem _wall;
    private readonly EntityLookupSystem _lookup;

    public MCWallMarkerOverlay()
    {
        IoCManager.InjectDependencies(this);

        _sprite = _entityManager.System<SpriteSystem>();
        _transform = _entityManager.System<TransformSystem>();
        _wall = _entityManager.System<MCWallOverlaySystem>();
        _lookup = _entityManager.System<EntityLookupSystem>();

        ZIndex = 2;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        handle.SetTransform(Matrix3x2.Identity);

        var rotation = -(args.Viewport.Eye?.Rotation ?? Angle.Zero);

        _walls.Clear();

        _lookup.GetEntitiesIntersecting(args.MapId, args.WorldBounds, _walls, LookupFlags.Static);

        foreach (var wall in _walls)
        {
            if (_wall.GetMarker(wall) is not { } marker)
                continue;

            var texture = _sprite.Frame0(marker);
            var size = texture.Size / (float) EyeManager.PixelsPerMeter;
            var center = _transform.GetWorldPosition(wall);
            var bounds = Box2.FromDimensions(center - size / 2, size);

            handle.DrawTextureRect(texture, new Box2Rotated(bounds, rotation, center));
        }
    }
}
