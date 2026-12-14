using System.Numerics;
using Content.Shared._MC.Xeno.Hive.Planning;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;

namespace Content.Client._MC.Xeno.Hive.Planning;

public sealed class MCHiveBasePreviewOverlaySystem : EntitySystem
{
    [Dependency] private readonly IOverlayManager _overlays = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
        _overlays.AddOverlay(new MCHiveBasePreviewOverlay());
    }

    /// <inheritdoc/>
    public override void Shutdown()
    {
        _overlays.RemoveOverlay<MCHiveBasePreviewOverlay>();
        base.Shutdown();
    }
}

public sealed class MCHiveBasePreviewOverlay : Overlay
{
    [Dependency] private readonly IEntityManager _entities = null!;
    [Dependency] private readonly IPlayerManager _players = null!;

    private readonly SpriteSystem _sprites;
    private readonly SharedTransformSystem _transform;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    public MCHiveBasePreviewOverlay()
    {
        IoCManager.InjectDependencies(this);
        _sprites = _entities.System<SpriteSystem>();
        _transform = _entities.System<SharedTransformSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (!_entities.TryGetComponent<MCHiveBasePreviewComponent>(_players.LocalEntity, out var preview))
            return;

        foreach (var (netSite, prototype) in preview.Sites)
        {
            var site = _entities.GetCoordinates(netSite);
            if (!site.IsValid(_entities))
                continue;

            var position = _transform.ToMapCoordinates(site);
            if (position.MapId != args.MapId || !args.WorldAABB.Contains(position.Position))
                continue;

            var rect = Box2.CenteredAround(position.Position, new Vector2(0.8f));
            args.WorldHandle.DrawTextureRect(_sprites.GetPrototypeIcon(prototype).Default, rect,
                Color.White.WithAlpha(preview.FullLayout ? 0.8f : 0.45f));
            if (!preview.FullLayout)
                continue;

            var color = prototype.Id switch
            {
                "MCWallXenoResinThick" => Color.Cyan,
                "MCDoorXenoResinThick" => Color.Orange,
                _ => Color.LightGreen,
            };
            args.WorldHandle.DrawRect(rect, color, false);
        }
    }
}
