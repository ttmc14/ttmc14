using System.Numerics;
using Content.Server._MC.AI.Sensors.Xeno;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Systems;
using Content.Shared.Physics;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.AI;
using Content.Shared._RMC14.Xenonids.Construction;
using Robust.Shared.Map.Components;
using Robust.Shared.Map;
using Robust.Shared.Utility;

namespace Content.Server._MC.AI.Sensors;

public sealed partial class MCAISensorNearestHostile : MCAISensor<MCAISensorNearestHostile>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.16);

    [DataField]
    public float VisionRadius = 10f;

    [DataField(required: true)]
    public string OutputTargetKey = string.Empty;
}

public sealed partial class MCAISensorNearestHostileSystem : MCAISensorSystem<MCAISensorNearestHostile>
{
    [Dependency] private readonly IMapManager _mapManager = null!;
    [Dependency] private readonly SharedMapSystem _maps = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly NpcFactionSystem _faction = null!;
    [Dependency] private readonly MobStateSystem _mobState = null!;
    [Dependency] private readonly MCAIXenoPerceptionSystem _perception = null!;

    private EntityQuery<TransformComponent> _transformQuery;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        _transformQuery = GetEntityQuery<TransformComponent>();
    }

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorNearestHostile> args)
    {
        var xform = Transform(entity);
        if (xform.GridUid is { } activeGrid && TryComp<MCAIXenoPerceptionComponent>(entity, out var perception))
        {
            var location = _transform.WithEntityId(xform.Coordinates, activeGrid);
            return ChooseFromSightings(entity, args.Sensor, xform, location, perception);
        }

        var position = _transform.GetWorldPosition(xform);
        var grid = CompOrNull<MapGridComponent>(xform.GridUid);
        var hostiles = _faction.GetNearbyHostiles((entity.Owner, null, null), args.Sensor.VisionRadius);

        entity.Comp.Memory.ContainerTryGet<EntityUid>(args.Sensor.OutputTargetKey, out var current);
        EntityUid? closestTarget = null;
        var closestDistance = float.MaxValue;

        foreach (var targetUid in hostiles)
        {
            if (Ai.RecentlyUnreachable(entity, targetUid))
                continue;

            if (!_transformQuery.TryGetComponent(targetUid, out var targetXform))
                continue;

            var targetWorldPos = _transform.GetWorldPosition(targetXform);
            var distance = Vector2.Distance(position, targetWorldPos);

            // Keep pursuing a visible, reachable opponent unless a substantially closer one appears.
            var score = targetUid == current ? distance * 0.65f : distance;
            if (score >= closestDistance)
                continue;

            if (_mobState.IsDead(targetUid) || !_interaction.InRangeUnobstructed(entity.Owner,
                    new EntityCoordinates(targetUid, 0, 0), args.Sensor.VisionRadius,
                    CollisionGroup.Impassable, other => other == targetUid))
                continue;

            // A visible opponent across a hole may be closer in a straight line but require a long detour.
            if (xform.GridUid is { } gridUid && grid is not null &&
                !HasFloorBetween(gridUid, grid, position, targetWorldPos))
            {
                score += args.Sensor.VisionRadius;
            }

            if (score >= closestDistance)
                continue;

            closestDistance = score;
            closestTarget = targetUid;
        }

        if (closestTarget is null)
        {
            entity.Comp.Memory.ContainerRemove<EntityUid>(args.Sensor.OutputTargetKey);
            return false;
        }

        entity.Comp.Memory.ContainerSet(args.Sensor.OutputTargetKey, closestTarget.Value);
        return true;
    }

    private bool ChooseFromSightings(Entity<MCAIAgentComponent> entity, MCAISensorNearestHostile sensor,
        TransformComponent transform, EntityCoordinates location, MCAIXenoPerceptionComponent perception)
    {
        var memory = entity.Comp.Memory;
        memory.ContainerTryGet<EntityUid>(sensor.OutputTargetKey, out var current);
        EntityUid? target = null;
        var best = float.MaxValue;
        var radiusSquared = sensor.VisionRadius * sensor.VisionRadius;
        var grid = CompOrNull<MapGridComponent>(location.EntityId);
        var worldPosition = _transform.GetWorldPosition(transform);
        var contacts = _perception.Observe((entity.Owner, perception), location);
        for (var i = 0; i < contacts.Count; i++)
        {
            var contact = contacts[i];
            var distance = Vector2.DistanceSquared(location.Position, contact.Coordinates.Position);
            if (distance > radiusSquared || TerminatingOrDeleted(contact.Target) || _mobState.IsDead(contact.Target) ||
                !_perception.IsActiveContact(contact.Target) || Transform(contact.Target).MapID != transform.MapID ||
                Ai.RecentlyUnreachable(entity, contact.Target))
                continue;

            var score = MathF.Sqrt(distance) * (contact.Target == current ? 0.65f : 1f);
            if (contact.Stationary && HasComp<XenoConstructionComponent>(entity))
            {
                score += sensor.VisionRadius;
            }

            if (score >= best)
                continue;

            if (grid is not null && !HasFloorBetween(location.EntityId, grid,
                    worldPosition, _transform.ToMapCoordinates(contact.Coordinates).Position))
            {
                score += sensor.VisionRadius;
            }

            if (score >= best)
                continue;

            target = contact.Target;
            best = score;
        }

        if (target is null && !HasComp<XenoConstructionComponent>(entity) &&
            _perception.GetSharedContact(entity, location) is { } sighting &&
            !Ai.RecentlyUnreachable(entity, sighting.Target) &&
            _transform.InRange(Transform(sighting.Target).Coordinates, location, sensor.VisionRadius + 6f))
        {
            target = sighting.Target;
        }

        if (target is { } seen)
        {
            memory.ContainerSet(sensor.OutputTargetKey, seen);
            return true;
        }

        memory.ContainerRemove<EntityUid>(sensor.OutputTargetKey);
        return false;
    }

    private bool HasFloorBetween(EntityUid uid, MapGridComponent grid, Vector2 from, Vector2 to)
    {
        var line = new GridLineEnumerator(_maps.WorldToTile(uid, grid, from), _maps.WorldToTile(uid, grid, to));
        while (line.MoveNext())
        {
            if (_maps.TryGetTileRef(uid, grid, line.Current, out var tile) && !tile.Tile.IsEmpty)
                continue;

            var point = _transform.ToMapCoordinates(_maps.GridTileToLocal(uid, grid, line.Current));
            if (!_mapManager.TryFindGridAt(point, out var other, out var floor) || other == uid ||
                !_maps.TryGetTileRef(other, floor, _maps.WorldToTile(other, floor, point.Position), out tile) ||
                tile.Tile.IsEmpty)
                return false;
        }

        return true;
    }
}
