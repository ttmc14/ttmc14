using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Xeno.Abilities.King;

/// <summary>
/// Identifies a King ability that starts from the action bar.
/// </summary>
[Serializable, NetSerializable]
public enum MCXenoKingCast : byte
{
    Nightfall,
    Petrify,
    PsychicSummon,
    ZeroForm,
    ShatteringRoar,
}

public sealed partial class MCXenoKingActionEvent : InstantActionEvent
{
    [DataField]
    public MCXenoKingCast Cast;
}

public sealed partial class MCXenoKingOffGuardActionEvent : EntityTargetActionEvent;

public sealed partial class MCXenoKingRoarActionEvent : WorldTargetActionEvent;

[Serializable, NetSerializable]
public sealed partial class MCXenoKingWindupEvent : SimpleDoAfterEvent
{
    public readonly NetEntity Action;

    public readonly MCXenoKingCast Cast;

    public readonly NetCoordinates Destination;

    /// <summary>
    /// Creates the windup completion event for the selected action and destination.
    /// </summary>
    public MCXenoKingWindupEvent(NetEntity action, MCXenoKingCast cast, NetCoordinates destination)
    {
        Action = action;
        Cast = cast;
        Destination = destination;
    }
}

/// <summary>
/// Requests that the local lights around the King be suppressed temporarily.
/// </summary>
public readonly record struct MCXenoKingNightfallEvent(EntityUid King);

/// <summary>
/// Notifies the server that the King has begun channeling Psychic Summon.
/// </summary>
[ByRefEvent]
public readonly record struct MCXenoKingSummonStartedEvent(EntityUid King);
