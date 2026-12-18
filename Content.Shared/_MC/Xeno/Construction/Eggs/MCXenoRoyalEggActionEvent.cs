using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Xeno.Construction.Eggs;

public sealed partial class MCXenoRoyalEggActionEvent : InstantActionEvent;

[Serializable, NetSerializable]
public sealed partial class MCXenoRoyalEggDoAfterEvent : SimpleDoAfterEvent
{
    public readonly NetEntity Action;

    /// <summary>
    /// Associates the completed egg-laying attempt with the action that started it.
    /// </summary>
    public MCXenoRoyalEggDoAfterEvent(NetEntity action)
    {
        Action = action;
    }
}
