using Content.Shared._MC.Xeno.QueueJoin.Events.Net;
using Content.Shared.Ghost;

namespace Content.Shared._MC.Xeno.QueueJoin;

public sealed partial class MCXenoHiveQueueJoinSystem
{
    private void OnOfferAccept(MCXenoHiveQueueJoinOfferAcceptEvent message, EntitySessionEventArgs args)
    {
        var userId = args.SenderSession.UserId;

        if (!Offers.TryGetValue(userId, out var offer) || offer.Id != message.OfferId)
            return;

        if (_timing.CurTime >= offer.Expires)
        {
            ExpireOffer(userId, removeFromQueue: !offer.KeepQueuePositionOnTimeout);
            return;
        }

        if (!_hiveJoin.TryGetLarvaSpawnWindow(offer.HiveEntity.Owner, out _))
        {
            ExpireOffer(userId, removeFromQueue: false);
            return;
        }

        Offers.Remove(userId);
        if (offer.TargetUid is { } targetUid)
            Reserved.Remove(targetUid);
        else
            DecrementPendingBurrowed(offer.HiveEntity);

        TryRemoveFromQueue(userId, offer.HiveEntity);

        if (!HasComp<GhostComponent>(args.SenderSession.AttachedEntity))
        {
            TryOffer(offer.HiveEntity);
            return;
        }

        if (_hiveJoin.JoinBurrowedLarva(args.SenderSession, offer.HiveEntity))
            return;

        _popup.PopupCursor("Failed to join the hive. The larva might no longer be available.", args.SenderSession);

        TryOffer(offer.HiveEntity);
    }

    private void OnOfferReject(MCXenoHiveQueueJoinOfferRejectEvent message, EntitySessionEventArgs args)
    {
        var userId = args.SenderSession.UserId;
        if (!Offers.TryGetValue(userId, out var offer) || offer.Id != message.OfferId)
            return;

        var expired = _timing.CurTime >= offer.Expires;
        ExpireOffer(userId, removeFromQueue: !expired || !offer.KeepQueuePositionOnTimeout);
    }
}
