using Content.Shared._MC.AI;
using Content.Shared.Interaction;
using Content.Shared.Physics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._MC.AI;

public sealed partial class MCAISystem
{
    internal const CollisionGroup ApproachMask =
        CollisionGroup.Impassable | CollisionGroup.InteractImpassable | CollisionGroup.BarricadeImpassable;

    internal static bool AllowsWork(MCAIMemory memory)
    {
        return !memory.StateHas(MCAIFacts.Threatened) && !memory.StateHas(MCAIFacts.Retreat) &&
            !memory.StateHas(MCAIFacts.Recover);
    }

    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly SharedMapSystem _maps = null!;

    internal bool IsOnWorkTile(EntityUid agent, EntityCoordinates site)
    {
        var xform = Transform(agent);
        return xform.GridUid == site.EntityId && TryComp<MapGridComponent>(site.EntityId, out var grid) &&
            _maps.TileIndicesFor(site.EntityId, grid, xform.Coordinates) ==
            _maps.TileIndicesFor(site.EntityId, grid, site);
    }

    internal bool InReach(EntityUid agent, EntityUid target, float range)
    {
        return InReach(agent, new EntityCoordinates(target, 0, 0), range);
    }

    internal bool InReach(EntityUid agent, EntityCoordinates target, float range)
    {
        return _interaction.InRangeUnobstructed(agent, target, range, ApproachMask, uid => uid == target.EntityId);
    }

    internal bool RecentlyUnreachable(EntityUid agent, EntityUid target)
    {
        return TryComp<MCAIUnreachableTargetsComponent>(agent, out var targets) &&
               targets.RetryAt.TryGetValue(target, out var retry) && retry > _timing.CurTime;
    }

    internal HashSet<EntityUid>? CopyUnreachableTargets(EntityUid agent)
    {
        if (!TryComp<MCAIUnreachableTargetsComponent>(agent, out var targets))
            return null;

        HashSet<EntityUid>? blocked = null;
        foreach (var (uid, retry) in targets.RetryAt)
        {
            if (retry > _timing.CurTime)
            {
                (blocked ??= []).Add(uid);
            }
        }

        return blocked;
    }

    internal bool RecentlyUnreachable(EntityUid agent, EntityCoordinates destination)
    {
        return TryComp<MCAIUnreachableTargetsComponent>(agent, out var targets) &&
               targets.DestinationRetryAt.TryGetValue(destination, out var retry) && retry > _timing.CurTime;
    }

    internal bool HasFailedDestination(EntityUid agent, EntityUid grid)
    {
        if (!TryComp<MCAIUnreachableTargetsComponent>(agent, out var targets))
            return false;

        foreach (var (site, retry) in targets.DestinationRetryAt)
        {
            if (site.EntityId == grid && retry > _timing.CurTime)
                return true;
        }

        return false;
    }

    internal void DeferDestination(EntityUid agent, EntityCoordinates destination)
    {
        var targets = EnsureComp<MCAIUnreachableTargetsComponent>(agent);
        foreach (var (site, retry) in targets.DestinationRetryAt)
        {
            if (retry <= _timing.CurTime || site.EntityId != destination.EntityId)
            {
                targets.DestinationRetryAt.Remove(site);
            }
        }

        targets.DestinationRetryAt[destination] = _timing.CurTime + TimeSpan.FromSeconds(20);
    }

    internal void DeferTarget(Entity<MCAIAgentComponent> agent, string key, EntityUid target, TimeSpan? delay = null)
    {
        var targets = EnsureComp<MCAIUnreachableTargetsComponent>(agent);
        foreach (var (uid, retry) in targets.RetryAt)
        {
            if (retry <= _timing.CurTime || TerminatingOrDeleted(uid))
            {
                targets.RetryAt.Remove(uid);
            }
        }

        targets.RetryAt[target] = _timing.CurTime + (delay ?? TimeSpan.FromSeconds(6));
        agent.Comp.Memory.ContainerRemove<EntityUid>(key);
        foreach (var sensor in agent.Comp.Sensors)
        {
            sensor.UpdateNext = TimeSpan.Zero;
        }
    }
}

[ByRefEvent]
public readonly record struct MCAIDestinationFailedEvent(EntityCoordinates Destination);
