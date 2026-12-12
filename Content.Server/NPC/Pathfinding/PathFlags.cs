namespace Content.Server.NPC.Pathfinding;

[Flags]
public enum PathFlags : ushort
{
    None = 0,

    /// <summary>
    /// Do we have any form of access.
    /// </summary>
    Access = 1 << 0,

    /// <summary>
    /// Can we pry airlocks if necessary.
    /// </summary>
    Prying = 1 << 1,

    /// <summary>
    /// Can stuff like walls be broken.
    /// </summary>
    Smashing = 1 << 2,

    /// <summary>
    /// Can we climb it like a table or railing.
    /// </summary>
    Climbing = 1 << 3,

    /// <summary>
    /// Can we open stuff that requires interaction (e.g. click-open doors).
    /// </summary>
    Interact = 1 << 4,
    BreakBarricades = 1 << 5,

    /// <summary>
    /// Can open resin doors using xeno access.
    /// </summary>
    OpenResinDoors = 1 << 6,

    /// <summary>
    /// Can break destructible doors when a walkable route is unavailable.
    /// </summary>
    BreakDoors = 1 << 7,

    /// <summary>
    /// Can break destructible windows after searching for an open route.
    /// </summary>
    BreakWindows = 1 << 8,

    /// <summary>
    /// Prevents entering burning tiles while allowing an agent to leave a fire.
    /// </summary>
    AvoidFire = 1 << 9,
}
