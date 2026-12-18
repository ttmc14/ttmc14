using Content.Shared.DoAfter;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Xeno.Abilities.General.PrimordialShot;

[Serializable, NetSerializable]
public sealed partial class MCXenoPrimordialShotDoAfterEvent : SimpleDoAfterEvent
{
    public readonly NetEntity Action;

    public readonly NetCoordinates Aim;

    public MCXenoPrimordialShotDoAfterEvent(NetEntity action, NetCoordinates aim)
    {
        Action = action;
        Aim = aim;
    }
}
