using Content.Shared.DoAfter;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Xeno.Abilities.King.Conqueror;

[Serializable, NetSerializable]
public sealed partial class MCXenoConquerorDominationDoAfterEvent : SimpleDoAfterEvent
{
    public readonly NetCoordinates Destination;

    public readonly NetEntity Action;

    public MCXenoConquerorDominationDoAfterEvent(NetCoordinates destination, NetEntity action)
    {
        Destination = destination;
        Action = action;
    }
}
