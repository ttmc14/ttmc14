using System.Numerics;
using Content.Server._MC.AI;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared.Item;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Server._MC.Roomba;

/// <summary>
/// Targets stationary items on the assigned floor, independently of incidental pickup.
/// </summary>
public sealed partial class MCAISensorRoombaItems : MCAISensor<MCAISensorRoombaItems>
{
    [DataField(required: true)]
    public string TargetKey = string.Empty;

    [DataField(required: true)]
    public TimeSpan MinimumAge;

    /// <inheritdoc/>
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.5);

    /// <inheritdoc/>
    public override void OnFilteredOut(MCAIMemory memory)
    {
        base.OnFilteredOut(memory);
        memory.ContainerRemove<EntityUid>(TargetKey);
    }
}

/// <summary>
/// Keeps a selected item until it moves, leaves the territory or becomes unreachable.
/// </summary>
public sealed partial class MCAISensorRoombaItemsSystem : MCAISensorSystem<MCAISensorRoombaItems>
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly MCAIFloorNavigationSystem _navigation = default!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorRoombaItems> args)
    {
        var sensor = args.Sensor;
        var robot = Transform(entity);
        if (robot.GridUid is not { } grid || !_navigation.IsInside(entity))
        {
            args.Memory.ContainerRemove<EntityUid>(sensor.TargetKey);
            return false;
        }

        var items = GetEntityQuery<ItemComponent>();
        if (args.Memory.ContainerTryGet<EntityUid>(sensor.TargetKey, out var target) && IsCandidate(target))
            return true;

        args.Memory.ContainerRemove<EntityUid>(sensor.TargetKey);
        var nearest = float.MaxValue;
        var children = Transform(grid).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (!IsCandidate(child))
                continue;

            var distance = Vector2.DistanceSquared(robot.LocalPosition, Transform(child).LocalPosition);
            if (distance >= nearest)
                continue;

            nearest = distance;
            target = child;
        }

        if (nearest == float.MaxValue)
            return false;

        args.Memory.ContainerSet(sensor.TargetKey, target);
        return true;

        bool IsCandidate(EntityUid item)
        {
            if (!items.HasComp(item) || Ai.RecentlyUnreachable(entity, item))
                return false;

            var xform = Transform(item);
            return xform.ParentUid == grid && !xform.Anchored &&
                   (_timing.CurTick.Value - xform.LastModifiedTick.Value) * _timing.TickPeriod > sensor.MinimumAge &&
                   _navigation.CanTarget(entity, xform.Coordinates);
        }
    }
}

public sealed partial class MCRoombaSystem
{
    [Dependency] private readonly MCAIFloorNavigationSystem _navigation = default!;

    private void ApplyAreas(Entity<MCRoombaConsoleComponent> ent)
    {
        if (ent.Comp.Active is { } agent && Transform(ent).GridUid is { } home)
        {
            _navigation.SetTerritory(agent, home, ent.Comp.Excluded, ent.Comp.ExcludeUnmarked);
        }

        Refresh(ent);
    }

    private void Collect(Entity<MCRoombaConsoleComponent> ent, EntityUid agent, Entity<MapGridComponent> home)
    {
        if (!TryComp<MCRoombaComponent>(agent, out var bot) || bot.Console != ent.Owner ||
            _timing.CurTime < bot.NextPickup)
            return;

        bot.NextPickup = _timing.CurTime + TimeSpan.FromSeconds(0.15);
        var xform = Transform(agent);
        if (xform.GridUid != home.Owner || !_navigation.IsInside(agent))
            return;

        var index = _maps.CoordinatesToTile(home, home.Comp, xform.Coordinates);
        CollectTile(ent, _maps.GridTileToLocal(home, home.Comp, index), agent);
    }
}
