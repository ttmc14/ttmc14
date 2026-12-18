using Content.Shared.Actions;

namespace Content.Shared._MC.Xeno.Abilities.Queen;

public enum MCXenoQueenSupportMode : byte
{
    PlasmaScreech,
    FrenzyScreech,
    Bulwark,
}

public sealed partial class MCXenoQueenSupportActionEvent : InstantActionEvent
{
    [DataField]
    public MCXenoQueenSupportMode Mode;
}

public sealed partial class MCXenoQueenGivePlasmaActionEvent : EntityTargetActionEvent;

/// <summary>
/// Raised on the Queen when a basic Screech succeeds.
/// </summary>
[ByRefEvent]
public readonly record struct MCXenoQueenScreechedEvent;
