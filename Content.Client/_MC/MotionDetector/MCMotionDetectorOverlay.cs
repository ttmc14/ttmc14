using System.Numerics;
using Content.Shared._MC.MotionDetector.Events;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Map;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client._MC.MotionDetector;

public sealed class MCMotionDetectorOverlay : Overlay
{
    private static readonly ResPath BlipRsi = new("_MC/Interface/Hud/motion_detector.rsi");
    private static readonly SpriteSpecifier.Rsi CloseHostile = new(BlipRsi, "close_blip_hostile");
    private static readonly SpriteSpecifier.Rsi CloseFriendly = new(BlipRsi, "close_blip_friendly");
    private static readonly SpriteSpecifier.Rsi EdgeHostile = new(BlipRsi, "edge_blip_hostile");
    private static readonly SpriteSpecifier.Rsi EdgeFriendly = new(BlipRsi, "edge_blip_friendly");

    private readonly IEntityManager _entities;
    private readonly SpriteSystem _sprites;
    private readonly SharedTransformSystem _transform;
    private readonly IReadOnlyDictionary<NetEntity, (MCMotionDetectorBlip[] Blips, TimeSpan Received)> _scans;
    private readonly IGameTiming _timing;

    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

    internal MCMotionDetectorOverlay(
        IEntityManager entities,
        SpriteSystem sprites,
        IReadOnlyDictionary<NetEntity, (MCMotionDetectorBlip[] Blips, TimeSpan Received)> scans,
        IGameTiming timing)
    {
        _entities = entities;
        _sprites = sprites;
        _transform = entities.System<SharedTransformSystem>();
        _scans = scans;
        _timing = timing;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (_scans.Count == 0 || args.ViewportControl is not { } viewport)
            return;

        var matrix = viewport.GetWorldToScreenMatrix();

        var halfSize = new Vector2(Vector2.TransformNormal(Vector2.UnitX, matrix).Length() * 0.5f);
        var viewportMin = (Vector2) args.ViewportBounds.TopLeft;
        var viewportMax = (Vector2) args.ViewportBounds.BottomRight;

        var viewportBounds = new UIBox2(viewportMin, viewportMax);
        var drawMin = viewportMin + halfSize;
        var drawMax = viewportMax - halfSize;
        if (drawMin.X >= drawMax.X || drawMin.Y >= drawMax.Y)
            return;

        foreach (var scan in _scans.Values)
        {
            var elapsed = (float) (_timing.CurTime - scan.Received).TotalSeconds;
            foreach (var blip in scan.Blips)
            {
                if (!_entities.TryGetEntity(blip.Position.NetEntity, out var anchor))
                    continue;

                var coordinates = new EntityCoordinates(anchor.Value, blip.Position.Position);
                var position = _transform.ToMapCoordinates(coordinates);
                if (position.MapId != args.MapId)
                    continue;

                var screen = Vector2.Transform(position.Position, matrix);
                var edge = !viewportBounds.Contains(screen);

                var specifier = edge
                    ? (blip.Hostile ? EdgeHostile : EdgeFriendly)
                    : (blip.Hostile ? CloseHostile : CloseFriendly);

                var state = _sprites.GetState(specifier);
                if (elapsed >= state.AnimationLength)
                    continue;

                var direction = edge && state.RsiDirections == RsiDirectionType.Dir8
                    ? GetEdgeDirection(screen - Vector2.Clamp(screen, viewportMin, viewportMax))
                    : RsiDirection.South;

                var frame = 0;
                var time = elapsed;
                while (frame < state.DelayCount - 1 && time >= state.GetDelay(frame))
                {
                    time -= state.GetDelay(frame);
                    frame++;
                }

                var texture = state.GetFrame(direction, frame);
                var center = Vector2.Clamp(screen, drawMin, drawMax);
                args.ScreenHandle.DrawTextureRect(texture, new UIBox2(center - halfSize, center + halfSize));
            }
        }
    }

    private static RsiDirection GetEdgeDirection(Vector2 offset) =>
        (float.Sign(offset.X), float.Sign(offset.Y)) switch
        {
            (0, -1) => RsiDirection.North,
            (0, 1) => RsiDirection.South,
            (-1, 0) => RsiDirection.West,
            (1, 0) => RsiDirection.East,
            (-1, -1) => RsiDirection.NorthWest,
            (1, -1) => RsiDirection.NorthEast,
            (-1, 1) => RsiDirection.SouthWest,
            (1, 1) => RsiDirection.SouthEast,
            _ => RsiDirection.South,
        };
}
