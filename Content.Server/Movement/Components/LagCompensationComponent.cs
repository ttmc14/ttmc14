using Content.Server.Movement.Systems;
using Robust.Shared.Map;

namespace Content.Server.Movement.Components;

/// <summary>
/// Stores recent movement and the pose preceding the oldest buffered move.
/// </summary>
[RegisterComponent]
[Access(typeof(LagCompensationSystem))]
public sealed partial class LagCompensationComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public readonly Queue<(TimeSpan Time, EntityCoordinates Position, Angle Rotation)> Positions = new();

    // Pose immediately before the oldest retained movement.
    [ViewVariables(VVAccess.ReadWrite)]
    public (EntityCoordinates Coordinates, Angle Rotation) PreviousPose;
}
