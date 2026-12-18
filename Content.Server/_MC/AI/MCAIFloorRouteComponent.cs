using Robust.Shared.Map;

namespace Content.Server._MC.AI;

/// <summary>
/// Holds a short-lived grid-local route for an agent following floor waypoints.
/// </summary>
[RegisterComponent]
[Access(typeof(MCAIFloorNavigationSystem))]
public sealed partial class MCAIFloorRouteComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public readonly Stack<EntityCoordinates> Steps = new();

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityCoordinates? Goal;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan RetryAt;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan? DoorDeadline;
}
