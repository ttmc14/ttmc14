using System.Numerics;
using Content.Server._MC.Xeno.Hive.Planning;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.Mobs.Systems;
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

    [DataField]
    public MCAIExploreScope Scope;

    [DataField(required: true)]
    public string OutputTargetKey = string.Empty;
}

public enum MCAIExploreScope : byte
{
    Local,
    Hive,
    Scout,
}

public sealed partial class MCAIActionFindExplorePointSystem : MCAIActionSystem<MCAIActionFindExplorePoint>
{
    [Dependency] private readonly SharedMapSystem _mapSystem = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly IRobustRandom _random = null!;
    [Dependency] private readonly TurfSystem _turf = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hives = null!;
    [Dependency] private readonly MCHivePlanningSystem _planning = null!;
    [Dependency] private readonly MCAIFireHazardSystem _fire = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity,
        MCAIActionFindExplorePoint action, float frameTime)
    {
        var destination = PickDestination(entity, Transform(entity), action);
        if (destination is null)
            return MCAIActionStatus.Failed;

        entity.Comp.Memory.ContainerSet(action.OutputTargetKey, destination.Value);

        return MCAIActionStatus.Finished;
    }

    private EntityCoordinates? PickDestination(Entity<MCAIAgentComponent> agent, TransformComponent transform,
        MCAIActionFindExplorePoint action)
    {
        if (transform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid) ||
            action.SampleDirections <= 0)
            return null;

        var position = _transform.WithEntityId(transform.Coordinates, gridUid).Position;
        EntityCoordinates? center = action.Scope == MCAIExploreScope.Hive
            ? GetPatrolCenter(agent, new EntityCoordinates(gridUid, position))
            : null;

        if (center is { } home && Vector2.DistanceSquared(position, home.Position) > 100f &&
            !Ai.RecentlyUnreachable(agent, home))
            return home;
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
        var oldest = TimeSpan.MinValue;
        var fire = _fire.IsProtected(agent) ? null : _fire.GetTiles(gridUid);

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
                if (Ai.RecentlyUnreachable(agent, site) || fire?.Contains(tileIndices) == true ||
                    center is { } house && Vector2.DistanceSquared(house.Position, site.Position) > 100f ||
                    _turf.IsTileBlocked(gridUid, tileIndices, MCAISystem.ApproachMask, grid))
                    continue;

                if (action.Scope == MCAIExploreScope.Scout)
                {
                    var age = _planning.GetScoutSectorAge(agent, site);
                    if (age is { } time && time > oldest && Ai.InReach(agent, site, 0f))
                    {
                        oldest = time;
                        fallback = site;
                    }

                    continue;
                }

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

    private EntityCoordinates GetPatrolCenter(Entity<MCAIAgentComponent> entity, EntityCoordinates here)
    {
        var hive = _hives.GetHive(entity.Owner)?.Owner;
        if (hive is { } hiveUid && _planning.GetBaseCenter(hiveUid, here.EntityId) is { } center)
            return center;

        var memory = entity.Comp.Memory;
        if (memory.ContainerTryGet<EntityCoordinates>("PatrolCenter", out var previous) &&
            previous.EntityId == here.EntityId)
            return previous;

        var closest = here;
        var best = 12f * 12f;
        if (hive is { } owner)
        {
            foreach (var (ally, _) in _lookup.GetEntitiesInRange<XenoComponent>(here, 12f, LookupFlags.Uncontained))
            {
                if (ally == entity.Owner || !_hives.IsMember(ally, owner) || !_mobs.IsAlive(ally) ||
                    Transform(ally).GridUid != here.EntityId)
                    continue;

                var site = _transform.WithEntityId(Transform(ally).Coordinates, here.EntityId);
                var distance = Vector2.DistanceSquared(site.Position, here.Position);
                if (distance >= best)
                    continue;

                best = distance;
                closest = site;
            }
        }

        memory.ContainerSet("PatrolCenter", closest);
        return closest;
    }
}
