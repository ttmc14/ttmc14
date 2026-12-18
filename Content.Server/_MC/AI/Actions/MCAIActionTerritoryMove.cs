using Content.Server.NPC.Pathfinding;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;

namespace Content.Server._MC.AI.Actions;

/// <summary>
/// Selects patrol or recovery movement at a fraction of the agent's sprint speed.
/// </summary>
public sealed partial class MCAIActionTerritoryMove : MCAIAction<MCAIActionTerritoryMove>
{
    [DataField]
    public bool ReturnHome;

    [DataField]
    public float Speed = 1f;
}

/// <summary>
/// Follows the current territory policy until interrupted by the planner.
/// </summary>
public sealed partial class MCAIActionTerritoryMoveSystem : MCAIActionSystem<MCAIActionTerritoryMove>
{
    [Dependency] private MCAIFloorNavigationSystem _navigation = default!;

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity,
        MCAIActionTerritoryMove action, float frameTime)
    {
        if (action.ReturnHome == _navigation.IsInside(entity))
            return MCAIActionStatus.Finished;

        if (action.ReturnHome)
        {
            _navigation.Navigate(entity, null, PathFlags.Interact, action.Speed);
            return MCAIActionStatus.Running;
        }

        _navigation.Patrol(entity, action.Speed);
        return MCAIActionStatus.Running;
    }

    protected override void OnActionShutdown(Entity<MCAIAgentComponent> entity,
        ref MCAIActionShutdownEvent<MCAIActionTerritoryMove> args)
    {
        _navigation.Stop(entity);
    }
}
