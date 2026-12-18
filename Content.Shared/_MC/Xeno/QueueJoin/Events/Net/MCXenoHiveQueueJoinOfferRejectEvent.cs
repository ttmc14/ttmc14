using Robust.Shared.Serialization;

namespace Content.Shared._MC.Xeno.QueueJoin.Events.Net;

[Serializable, NetSerializable]
public sealed class MCXenoHiveQueueJoinOfferRejectEvent : EntityEventArgs
{
    public uint OfferId;
}
