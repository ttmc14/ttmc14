using System.Numerics;
using System.Threading;
using Content.Server.NPC.HTN.PrimitiveTasks.Operators;
using Content.Server.NPC.Pathfinding;
using Content.Server.NPC.Systems;
using Content.Shared.DoAfter;
using Content.Shared.NPC;
using Content.Shared.Physics;
using Robust.Shared.Map;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server.NPC.Components;

/// <summary>
/// Added to NPCs that are moving.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
[Access(typeof(NPCSteeringSystem), typeof(NPCJukeSystem), typeof(NPCCombatSystem), typeof(MoveToOperator),
    Other = AccessPermissions.ReadExecute)]
public sealed partial class NPCSteeringComponent : Component
{
    /// <summary>
    /// Speed fraction for a validated adjacent tile, or null for standard context steering.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float? FloorStepSpeed;

    #region Context Steering

    /// <summary>
    /// Used to override seeking behavior for context steering.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public bool CanSeek = true;

    /// <summary>
    /// Radius for collision avoidance.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float Radius = 0.35f;

    [ViewVariables, DataField]
    public float[] Interest = new float[SharedNPCSteeringSystem.InterestDirections];

    [ViewVariables, DataField]
    public float[] Danger = new float[SharedNPCSteeringSystem.InterestDirections];

    // TODO: Update radius, also danger points debug only
    [ViewVariables(VVAccess.ReadWrite)]
    public readonly List<Vector2> DangerPoints = new();

    #endregion

    /// <summary>
    /// Set to true from other systems if you wish to force the NPC to move closer.
    /// </summary>
    [DataField("forceMove")]
    public bool ForceMove = false;

    [DataField("lastSteerDirection")]
    public Vector2 LastSteerDirection = Vector2.Zero;

    /// <summary>
    /// Last position we considered for being stuck.
    /// </summary>
    [DataField("lastStuckCoordinates")]
    public EntityCoordinates LastStuckCoordinates;

    [DataField("lastStuckTime", customTypeSerializer:typeof(TimeOffsetSerializer))]
    [AutoPausedField]
    public TimeSpan LastStuckTime;

    public const float StuckDistance = 1f;

    /// <summary>
    /// Distance at the last measurable advance towards a stationary grid destination.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float BestApproachDistance;

    [ViewVariables(VVAccess.ReadWrite)]
    [AutoPausedField]
    public TimeSpan? ApproachDeadline;

    /// <summary>
    /// Have we currently requested a path.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public bool Pathfind => PathfindToken != null;

    /// <summary>
    /// Are we considered arrived if we have line of sight of the target.
    /// </summary>
    [DataField("arriveOnLineOfSight")]
    public bool ArriveOnLineOfSight = false;

    /// <summary>
    /// How long the target has been in line of sight if applicable.
    /// </summary>
    [DataField("lineOfSightTimer")]
    public float LineOfSightTimer = 0f;

    [DataField("lineOfSightTimeRequired")]
    public float LineOfSightTimeRequired = 0.5f;

    [ViewVariables(VVAccess.ReadWrite)]
    public CancellationTokenSource? PathfindToken = null;

    /// <summary>
    /// Current path we're following to our coordinates.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public Queue<PathPoly> CurrentPath = new();

    /// <summary>
    /// End target that we're trying to move to.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityCoordinates Coordinates;

    /// <summary>
    /// How close are we trying to get to the coordinates before being considered in range.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float Range = 0.2f;

    /// <summary>
    /// How far does the last node in the path need to be before considering re-pathfinding.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float RepathRange = 1.5f;

    /// <summary>
    /// Collision layers that must be clear before stopping within range of the destination.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public CollisionGroup ArrivalMask;

    /// <summary>
    /// Keeps local avoidance on traversable floor when the path lies along the edge of a grid.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public bool StayOnGrid;

    /// <summary>
    /// Whether the selected route requires breaking a barricade.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public bool BreachingPath;

    /// <summary>
    /// The current obstacle and the last observed progress in breaking it.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? BreachTarget;

    [ViewVariables(VVAccess.ReadWrite)]
    public float BreachDamageRemaining;

    [ViewVariables(VVAccess.ReadWrite)]
    [AutoPausedField]
    public TimeSpan BreachProgressAt;

    public const int FailedPathLimit = 3;

    /// <summary>
    /// How many times we've failed to pathfind. Once this hits the limit we'll stop steering.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public int FailedPathCount;

    [ViewVariables(VVAccess.ReadWrite)]
    public SteeringStatus Status = SteeringStatus.Moving;

    [ViewVariables(VVAccess.ReadWrite)]
    public PathFlags Flags = PathFlags.None;

    /// <summary>
    /// If the NPC is using a do_after to clear an obstacle.
    /// </summary>
    [DataField("doAfterId")]
    public DoAfterId? DoAfterId = null;
}

public enum SteeringStatus : byte
{
    /// <summary>
    /// If we can't reach the target (e.g. different map).
    /// </summary>
    NoPath,

    /// <summary>
    /// Are we moving towards our target
    /// </summary>
    Moving,

    /// <summary>
    /// Are we currently in range of our target.
    /// </summary>
    InRange,
}
