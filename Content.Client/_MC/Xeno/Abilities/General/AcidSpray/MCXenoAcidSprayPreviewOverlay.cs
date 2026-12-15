using System.Collections.Generic;
using System.Numerics;
using Content.Client.UserInterface.Systems.Actions;
using Content.Shared._MC.Xeno.Abilities.General.AcidSpray;
using Content.Shared._RMC14.CCVar;
using Content.Shared.Actions.Components;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Timing;

namespace Content.Client._MC.Xeno.Abilities.General.AcidSpray;

/// <summary>
/// Outlines the tiles that the targeted acid spray will reach.
/// </summary>
public sealed class MCXenoAcidSprayPreviewOverlay : Overlay
{
    [Dependency] private readonly IConfigurationManager _config = default!;
    [Dependency] private readonly IEyeManager _eye = default!;
    [Dependency] private readonly IEntityManager _entities = default!;
    [Dependency] private readonly IInputManager _input = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IUserInterfaceManager _ui = default!;

    private readonly MCXenoAcidSpraySystem _spray;
    private readonly SharedMapSystem _map;
    private readonly SharedTransformSystem _transform;
    private readonly List<TileRef> _previewTiles = new();
    private readonly HashSet<Vector2i> _tiles = new();
    private (GameTick Tick, EntityUid Player, EntityUid Grid, Vector2i Origin, Vector2i Target)? _lastPreview;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    public MCXenoAcidSprayPreviewOverlay()
    {
        IoCManager.InjectDependencies(this);
        _spray = _entities.System<MCXenoAcidSpraySystem>();
        _map = _entities.System<SharedMapSystem>();
        _transform = _entities.System<SharedTransformSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (!_config.GetCVar(RMCCVars.RMCXenoAbilityPreviews) || _player.LocalEntity is not { } player ||
            !_entities.TryGetComponent<MCXenoAcidSprayComponent>(player, out var spray) ||
            _ui.GetUIController<ActionUIController>().SelectingTargetFor is not { } action ||
            !_entities.TryGetComponent<WorldTargetActionComponent>(action, out var worldTarget) ||
            worldTarget.Event is not MCXenoAcidSprayActionEvent)
        {
            _lastPreview = null;
            _previewTiles.Clear();
            _tiles.Clear();
            return;
        }

        var target = _eye.PixelToMap(_input.MouseScreenPosition);
        if (target.MapId == MapId.Nullspace || target.MapId != args.MapId ||
            target.MapId != _transform.GetMapId(player))
            return;

        if (!_entities.TryGetComponent<TransformComponent>(player, out var xform) ||
            xform.GridUid is not { } gridUid || !_entities.TryGetComponent<MapGridComponent>(gridUid, out var grid))
            return;

        var key = (_timing.CurTick, player, gridUid,
            _map.TileIndicesFor(gridUid, grid, xform.Coordinates), _map.TileIndicesFor(gridUid, grid, target));
        if (_lastPreview != key)
        {
            _lastPreview = key;
            _spray.CollectPreviewTiles((player, spray), _transform.ToCoordinates(player, target), _previewTiles);
            _tiles.Clear();
            foreach (var tile in _previewTiles)
                _tiles.Add(tile.GridIndices);
        }

        var color = spray.PreviewColor;
        var halfThickness = spray.PreviewOutlineThickness / 2f;
        var matrix = _transform.GetWorldMatrix(gridUid);
        foreach (var tile in _tiles)
        {
            var bottomLeft = new Vector2(tile.X, tile.Y) * grid.TileSize;
            var bottomRight = bottomLeft + Vector2.UnitX * grid.TileSize;
            var topLeft = bottomLeft + Vector2.UnitY * grid.TileSize;
            var topRight = bottomRight + Vector2.UnitY * grid.TileSize;

            if (!_tiles.Contains(tile + Vector2i.Down))
                DrawEdge(args.WorldHandle, matrix, bottomLeft, bottomRight, color, halfThickness);
            if (!_tiles.Contains(tile + Vector2i.Up))
                DrawEdge(args.WorldHandle, matrix, topLeft, topRight, color, halfThickness);
            if (!_tiles.Contains(tile + Vector2i.Left))
                DrawEdge(args.WorldHandle, matrix, bottomLeft, topLeft, color, halfThickness);
            if (!_tiles.Contains(tile + Vector2i.Right))
                DrawEdge(args.WorldHandle, matrix, bottomRight, topRight, color, halfThickness);
        }
    }

    private static void DrawEdge(
        DrawingHandleWorld handle,
        Matrix3x2 matrix,
        Vector2 from,
        Vector2 to,
        Color color,
        float halfThickness)
    {
        var start = Vector2.Transform(from, matrix);
        var end = Vector2.Transform(to, matrix);
        var delta = end - start;
        var center = (start + end) / 2f;
        var halfLength = delta.Length() / 2f;
        var box = new Box2(-halfLength, -halfThickness, halfLength, halfThickness).Translated(center);
        handle.DrawRect(new Box2Rotated(box, delta.ToAngle(), center), color);
    }
}
