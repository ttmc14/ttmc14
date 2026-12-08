using System.Numerics;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Modules;
using Content.Shared.Maps;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Random;

namespace Content.Server._MC.AI.Actions;

public sealed partial class MCAIActionFindExplorePoint : MCAIAction<MCAIActionFindExplorePoint>
{
    [DataField]
    public float ExploreRadius = 8f;

    [DataField]
    public int SampleDirections = 12;

    [DataField(required: true)]
    public string OutputTargetKey = string.Empty;
}

public sealed partial class MCAIActionFindExplorePointSystem : MCAIActionSystem<MCAIActionFindExplorePoint>
{
    [Dependency] private readonly SharedMapSystem _mapSystem = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly IRobustRandom _random = null!;
    [Dependency] private readonly TurfSystem _turf = null!;

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity,
        MCAIActionFindExplorePoint action, float frameTime)
    {
        var destination = PickDestination(entity, Transform(entity), action);
        if (destination is null)
            return MCAIActionStatus.Failed;

        entity.Comp.Memory.ContainerSet(action.OutputTargetKey, destination.Value);

        return MCAIActionStatus.Finished;
    }

    private EntityCoordinates? PickDestination(EntityUid agent, TransformComponent transform,
        MCAIActionFindExplorePoint action)
    {
        if (transform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid) ||
            action.SampleDirections <= 0)
            return null;

        var position = _transform.WithEntityId(transform.Coordinates, gridUid).Position;
        float[] distances =
        [
            action.ExploreRadius,
            action.ExploreRadius * 0.65f,
            action.ExploreRadius * 0.4f,
            action.ExploreRadius * 0.2f,
            2f,
        ];

        var angleStep = float.Tau / action.SampleDirections;
        var startDirection = _random.Next(action.SampleDirections);
        var preferClear = Ai.HasFailedDestination(agent, gridUid);
        EntityCoordinates? fallback = null;

        foreach (var dist in distances)
        {
            if (dist < 1f)
                continue;

            for (var i = 0; i < action.SampleDirections; i++)
            {
                var angle = angleStep * (startDirection + i);
                var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                var candidate = new EntityCoordinates(gridUid, position + dir * dist);
                var tileIndices = _mapSystem.TileIndicesFor(gridUid, grid, candidate);

                if (!_mapSystem.TryGetTileRef(gridUid, grid, tileIndices, out var tileRef) ||
                    tileRef.Tile.IsEmpty)
                    continue;

                var site = _mapSystem.GridTileToLocal(gridUid, grid, tileIndices);
                if (Ai.RecentlyUnreachable(agent, site) ||
                    _turf.IsTileBlocked(gridUid, tileIndices, MCAISystem.ApproachMask, grid))
                    continue;

                if (preferClear && !Ai.InReach(agent, site, 0f))
                {
                    fallback ??= site;
                    continue;
                }

                return site;
            }
        }

        return fallback;
    }
}
