using Content.Shared._CE.ZLevels.Core;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Line;

public sealed class MCLineSystem : EntitySystem
{
    private const float MaxBeamDistance = 500;

    [Dependency] private readonly IComponentFactory _componentFactory = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly IPrototypeManager _prototype = null!;

    [Dependency] private readonly MCBeamSystem _beams = null!;
    [Dependency] private readonly SharedMapSystem _map = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    /// <summary>
    /// Shows a segmented effect between two points on the same map.
    /// </summary>
    public void SpawnEffect(
        EntProtoId spawnId,
        EntityCoordinates start,
        EntityCoordinates end)
    {
        SpawnEffect(spawnId, spawnId, start, end);
    }

    /// <summary>
    /// Shows a segmented effect between two points on the same map.
    /// </summary>
    public void SpawnEffect(
        EntProtoId spawnId,
        EntProtoId dataId,
        EntityCoordinates start,
        EntityCoordinates end,
        ICommonSession? predictingSession = null)
    {
        SpawnEffect(spawnId, dataId, _transform.ToMapCoordinates(start),
            _transform.ToMapCoordinates(end), predictingSession);
    }

    /// <summary>
    /// Shows a segmented effect between two points on the same map.
    /// </summary>
    public void SpawnEffect(
        EntProtoId spawnId,
        MapCoordinates start,
        MapCoordinates end)
    {
        SpawnEffect(spawnId, spawnId, start, end);
    }

    /// <summary>
    /// Shows a segmented effect between two points on the same map.
    /// </summary>
    public void SpawnEffect(
        EntProtoId spawnId,
        EntProtoId dataId,
        MapCoordinates start,
        MapCoordinates end,
        ICommonSession? predictingSession = null)
    {
        if (_net.IsClient && predictingSession is null)
            return;

        if (start.MapId != end.MapId)
            return;

        if (!_prototype.TryIndex(dataId, out var entityPrototype))
            return;

        if (!entityPrototype.TryComp<MCLineComponent>(out var component, _componentFactory))
            return;

        if (!_beams.TryCreate(start.Position, end.Position, MaxBeamDistance, out var beam,
                component.Head is not null, component.Tail is not null, component.TailOffset))
        {
            return;
        }

        var angle = beam.Direction.ToAngle();
        var mapUid = _map.GetMap(start.MapId);
        var startCoords = new EntityCoordinates(mapUid, start.Position);
        var sprites = new List<MCLineSpriteData>(beam.Count + 2);
        if (component.Head is { } head)
        {
            var coords = GetNetCoordinates(new EntityCoordinates(mapUid, beam.Head));
            sprites.Add(new MCLineSpriteData(coords, angle, head, 1f, spawnId));
        }

        if (component.Body is { } body)
        {
            for (var i = 0; i < beam.Count; i++)
            {
                var coords = GetNetCoordinates(new EntityCoordinates(mapUid, beam.GetCenter(i)));
                sprites.Add(new MCLineSpriteData(coords, angle, body, beam.Step, spawnId));
            }
        }

        if (component.Tail is { } tail)
        {
            var coords = GetNetCoordinates(new EntityCoordinates(mapUid, beam.Tail));
            sprites.Add(new MCLineSpriteData(coords, angle.FlipPositive(), tail, 1f, spawnId));
        }

        if (sprites.Count == 0)
            return;

        var effect = new MCLineEffectEvent { Data = sprites };
        if (_net.IsClient)
        {
            RaiseLocalEvent(effect);
            return;
        }

        var filter = CEFilter.ZPvs(startCoords);
        if (predictingSession is not null)
        {
            filter.RemovePlayer(predictingSession);
        }

        RaiseNetworkEvent(effect, filter);
    }
}
