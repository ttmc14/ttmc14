using System.Numerics;
using Content.Server._MC.AI;
using Content.Server.NPC.Components;
using Content.Server.NPC.Pathfinding;
using Content.Shared._RMC14.Entrenching;
using Content.Shared._RMC14.Xenonids.Construction.ResinWhisper;
using Content.Shared.ActionBlocker;
using Content.Shared.Climbing;
using Content.Shared.DoAfter;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Interaction;
using Content.Shared.NPC;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Utility;
using ClimbableComponent = Content.Shared.Climbing.Components.ClimbableComponent;
using ClimbingComponent = Content.Shared.Climbing.Components.ClimbingComponent;

namespace Content.Server.NPC.Systems;

public sealed partial class NPCSteeringSystem
{
    [Dependency] private readonly ActionBlockerSystem _actionBlocker = null!;
    [Dependency] private readonly SharedDoorSystem _doors = null!;
    [Dependency] private readonly MCAIDemolitionSystem _demolition = null!;

    /*
     * For any custom path handlers, e.g. destroying walls, opening airlocks, etc.
     * Putting it onto steering seemed easier than trying to make a custom compound task for it.
     * I also considered task interrupts although the problem is handling stuff like pathfinding overlaps
     * Ideally we could do interrupts but that's TODO.
     */

    /*
     * TODO:
     * - Add path cap
     * - Circle cast BFS in LOS to determine targets.
     * - Store last known coordinates of X targets.
     * - Require line of sight for melee
     * - Add new behavior where they move to melee target's last known position (diffing theirs and current)
     *  then do the thing like from dishonored where it gets passed to a search system that opens random stuff.
     *
     * Also need to make sure it picks nearest obstacle path so it starts smashing in front of it.
     */


    private SteeringObstacleStatus TryHandleFlags(EntityUid uid, NPCSteeringComponent component, PathPoly poly)
    {
        DebugTools.Assert(!poly.Data.IsFreeSpace);
        // TODO: Store PathFlags on the steering comp
        // and be able to re-check it.

        var layer = 0;
        var mask = 0;

        if (TryComp<FixturesComponent>(uid, out var manager))
        {
            (layer, mask) = _physics.GetHardCollision(uid, manager);
        }
        else
        {
            return SteeringObstacleStatus.Failed;
        }

        // TODO: Should cache the fact we're doing this somewhere.
        // See https://github.com/space-wizards/space-station-14/issues/11475
        if ((poly.Data.CollisionLayer & mask) != 0x0 ||
            (poly.Data.CollisionMask & layer) != 0x0)
        {
            var id = component.DoAfterId;

            // Still doing what we were doing before.
            var doAfterStatus = _doAfter.GetStatus(id);

            switch (doAfterStatus)
            {
                case DoAfterStatus.Running:
                    return SteeringObstacleStatus.Continuing;
                case DoAfterStatus.Cancelled:
                    return SteeringObstacleStatus.Failed;
            }

            var obstacleEnts = new List<EntityUid>();

            GetObstacleEntities(poly, mask, layer, obstacleEnts);
            var isDoor = (poly.Data.Flags & PathfindingBreadcrumbFlag.Door) != 0x0;
            var isAccessRequired = (poly.Data.Flags & PathfindingBreadcrumbFlag.Access) != 0x0;
            var isClimbable = (poly.Data.Flags & PathfindingBreadcrumbFlag.Climb) != 0x0;

            if (isDoor && (component.Flags & PathFlags.OpenResinDoors) != 0)
            {
                foreach (var ent in obstacleEnts)
                {
                    if (!TryComp<DoorComponent>(ent, out var door))
                        continue;

                    if (door.State is DoorState.Open or DoorState.Opening)
                        return SteeringObstacleStatus.Continuing;

                    if (door.BumpOpen && _actionBlocker.CanInteract(uid, ent) &&
                        _interaction.InRangeUnobstructed(uid, ent) && _doors.TryOpen(ent, door, uid, quiet: true))
                        return SteeringObstacleStatus.Continuing;

                    if (door.ClickOpen && _interaction.InteractionActivate(uid, ent) &&
                        door.State is DoorState.Open or DoorState.Opening)
                        return SteeringObstacleStatus.Continuing;
                }
            }
            else if (isDoor && !isAccessRequired)
            {
                var doorQuery = GetEntityQuery<DoorComponent>();

                // ... At least if it's not a bump open.
                foreach (var ent in obstacleEnts)
                {
                    if (!doorQuery.TryGetComponent(ent, out var door))
                        continue;

                    if (!door.BumpOpen && (component.Flags & PathFlags.Interact) != 0x0)
                    {
                        if (door.State != DoorState.Opening)
                        {
                            _interaction.InteractionActivate(uid, ent);
                            return SteeringObstacleStatus.Continuing;
                        }
                    }
                }

                // If we get to here then didn't succeed for reasons.
            }

            if ((component.Flags & PathFlags.Prying) != 0x0 && isDoor)
            {
                var doorQuery = GetEntityQuery<DoorComponent>();

                // Get the relevant obstacle
                foreach (var ent in obstacleEnts)
                {
                    if (doorQuery.TryGetComponent(ent, out var door) && door.State != DoorState.Open)
                    {
                        // TODO: Use the verb.

                        if (door.State != DoorState.Opening)
                            _pryingSystem.TryPry(ent, uid, out id, uid);

                        component.DoAfterId = id;
                        return SteeringObstacleStatus.Continuing;
                    }
                }

                if (obstacleEnts.Count == 0)
                    return SteeringObstacleStatus.Completed;
            }
            // Try climbing obstacles
            else if ((component.Flags & PathFlags.Climbing) != 0x0 && isClimbable)
            {
                if (TryComp<ClimbingComponent>(uid, out var climbing))
                {
                    if (climbing.IsClimbing)
                    {
                        return SteeringObstacleStatus.Completed;
                    }
                    else if (climbing.NextTransition != null)
                    {
                        return SteeringObstacleStatus.Continuing;
                    }

                    var climbableQuery = GetEntityQuery<ClimbableComponent>();

                    // Get the relevant obstacle
                    foreach (var ent in obstacleEnts)
                    {
                        if (climbableQuery.TryGetComponent(ent, out var table) &&
                            _climb.CanVault(table, uid, uid, out _) &&
                            _climb.TryClimb(uid, uid, ent, out id, table, climbing))
                        {
                            component.DoAfterId = id;
                            return SteeringObstacleStatus.Continuing;
                        }
                    }
                }

                if (obstacleEnts.Count == 0)
                    return SteeringObstacleStatus.Completed;
            }
            var smash = (component.Flags & PathFlags.Smashing) != 0;
            var breakBarricade = component.BreachingPath && (component.Flags & PathFlags.BreakBarricades) != 0;
            var breakDoor = isDoor && (component.Flags & PathFlags.BreakDoors) != 0;
            var breakWindow = component.BreachingPath && (component.Flags & PathFlags.BreakWindows) != 0;
            if (smash || breakBarricade || breakDoor || breakWindow)
            {
                if (obstacleEnts.Count == 0)
                    return SteeringObstacleStatus.Completed;

                foreach (var obstacle in obstacleEnts)
                {
                    if (!_demolition.TryGetBreakDamage(obstacle, out var remaining) ||
                        !(smash || !_demolition.IsProtected(obstacle) &&
                            (breakBarricade && HasComp<BarricadeComponent>(obstacle) ||
                             breakDoor && HasComp<DoorComponent>(obstacle) ||
                             breakWindow && HasComp<MCAIWindowComponent>(obstacle))))
                        continue;

                    if (!smash && remaining >= 350f && _melee.TryGetWeapon(uid, out var weapon, out var melee))
                    {
                        var estimate = _demolition.EstimateMeleeSeconds(uid, remaining, weapon, melee);
                        if (_demolition.TryUseAcid(uid, obstacle, estimate))
                            return SteeringObstacleStatus.Continuing;
                    }

                    if (TryAttackObstacle(uid, component, obstacle, remaining))
                        return SteeringObstacleStatus.Continuing;
                }
            }

            return SteeringObstacleStatus.Failed;
        }

        return SteeringObstacleStatus.Completed;
    }

    private bool TryBreachStuckRoute(EntityUid uid, NPCSteeringComponent steering,
        EntityCoordinates coordinates, MapCoordinates position)
    {
        const PathFlags flags = PathFlags.BreakBarricades | PathFlags.BreakDoors | PathFlags.BreakWindows;
        if ((steering.Flags & flags) == 0)
            return false;

        var destination = _transform.ToMapCoordinates(steering.Coordinates);
        if (destination.MapId != position.MapId)
            return false;

        var course = destination.Position - position.Position;
        var (layer, mask) = _physics.GetHardCollision(uid);
        var obstacles = _lookup.GetEntitiesInRange(coordinates,
            SharedInteractionSystem.InteractionRange, LookupFlags.Static);
        foreach (var obstacle in obstacles)
        {
            if (!(HasComp<BarricadeComponent>(obstacle) && (steering.Flags & PathFlags.BreakBarricades) != 0 ||
                  HasComp<DoorComponent>(obstacle) && (steering.Flags & PathFlags.BreakDoors) != 0 ||
                  HasComp<MCAIWindowComponent>(obstacle) && (steering.Flags & PathFlags.BreakWindows) != 0) ||
                _demolition.IsProtected(obstacle) || !_demolition.TryGetBreakDamage(obstacle, out var remaining) ||
                !_physicsQuery.TryComp(obstacle, out var body) || !body.CanCollide || !body.Hard ||
                !HasBlockingFixture(obstacle, layer, mask))
                continue;

            var offset = _transform.GetWorldPosition(obstacle) - position.Position;
            if (Vector2.Dot(course, offset) <= 0 || !_interaction.InRangeUnobstructed(uid, obstacle))
                continue;

            if (TryComp<DoorComponent>(obstacle, out var door) &&
                (door.State is DoorState.Opening or DoorState.Open ||
                 _actionBlocker.CanInteract(uid, obstacle) && _doors.TryOpen(obstacle, door, uid, quiet: true)))
                return true;

            if (TryAttackObstacle(uid, steering, obstacle, remaining))
                return true;
        }

        return false;
    }

    private bool TryAttackObstacle(EntityUid uid, NPCSteeringComponent steering, EntityUid obstacle, float remaining)
    {
        if (steering.BreachTarget != obstacle || remaining < steering.BreachDamageRemaining)
        {
            steering.BreachTarget = obstacle;
            steering.BreachDamageRemaining = remaining;
            steering.BreachProgressAt = _timing.CurTime;
        }

        if (_timing.CurTime - steering.BreachProgressAt > TimeSpan.FromSeconds(7))
            return false;

        return _melee.TryGetWeapon(uid, out var weapon, out var melee) &&
               (melee.NextAttack > _timing.CurTime ||
                   _melee.AttemptLightAttack(uid, weapon, melee, obstacle, requireCombatMode: false));
    }

    private void GetObstacleEntities(PathPoly poly, int mask, int layer, List<EntityUid> ents)
    {
        // TODO: Can probably re-use this from pathfinding or something
        var intersecting = _entSetPool.Get();
        _lookup.GetLocalEntitiesIntersecting(poly.GraphUid, poly.Box.Enlarged(-0.01f), intersecting,
            LookupFlags.Static);
        foreach (var ent in intersecting)
        {
            if (_pathfindingIgnoreQuery.HasComp(ent) || !_physicsQuery.TryGetComponent(ent, out var body) ||
                !body.Hard ||
                !body.CanCollide ||
                !HasBlockingFixture(ent, layer, mask))
            {
                continue;
            }

            ents.Add(ent);
        }

        _entSetPool.Return(intersecting);
    }

    private bool HasBlockingFixture(EntityUid obstacle, int layer, int mask)
    {
        var (otherLayer, otherMask) = _physics.GetHardCollision(obstacle);
        return (layer & otherMask) != 0 || (mask & otherLayer) != 0;
    }

    private enum SteeringObstacleStatus : byte
    {
        Completed,
        Failed,
        Continuing
    }
}
