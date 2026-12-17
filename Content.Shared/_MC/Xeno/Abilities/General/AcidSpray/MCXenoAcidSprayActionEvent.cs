using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Xeno.Abilities.General.AcidSpray;

public sealed partial class MCXenoAcidSprayActionEvent : WorldTargetActionEvent;

[Serializable, NetSerializable]
public sealed partial class MCXenoAcidSprayDoAfterEvent : SimpleDoAfterEvent
{
    public readonly NetEntity Action;
    public readonly NetCoordinates Target;

    public MCXenoAcidSprayDoAfterEvent(NetEntity action, NetCoordinates target)
    {
        Action = action;
        Target = target;
    }
}
