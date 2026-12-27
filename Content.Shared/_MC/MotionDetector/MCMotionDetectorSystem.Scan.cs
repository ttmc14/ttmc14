using System.Numerics;
using Content.Shared._MC.Armor.Modules.Features.Loki;
using Content.Shared._MC.MotionDetector.Components;
using Content.Shared._MC.MotionDetector.Events;
using Content.Shared._RMC14.Weapons.Ranged.IFF;
using Content.Shared._RMC14.Xenonids;
using Content.Shared._RMC14.Xenonids.Invisibility;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.MotionDetector;

public sealed partial class MCMotionDetectorSystem
{
    private static readonly TimeSpan MovementWindow = TimeSpan.FromSeconds(1);

    [Dependency] private GunIFFSystem _iff = null!;
    [Dependency] private EntityLookupSystem _lookup = null!;
    [Dependency] private SharedTransformSystem _transform = null!;

    private readonly HashSet<Entity<MCMotionDetectorTargetComponent>> _nearby = [];
    private readonly HashSet<EntProtoId<IFFFactionComponent>> _operatorFactions = [];
    private readonly HashSet<EntProtoId<IFFFactionComponent>> _targetFactions = [];
    private readonly List<MCMotionDetectorBlip> _blips = [];

    [SubscribeLocalEvent]
    private void OnTargetMoved(Entity<MCMotionDetectorTargetComponent> target, ref MoveEvent args)
    {
        if (_net.IsClient || args.OnlyRotation)
            return;

        if (!args.ParentChanged && args.NewPosition.Position.Floored() == args.OldPosition.Position.Floored())
            return;

        target.Comp.LastMove = _timing.CurTime;
    }

    private void Scan(
        Entity<MCMotionDetectorComponent> detector,
        EntityUid user,
        ICommonSession session,
        TimeSpan now)
    {
        var userTransform = Transform(user);
        if (userTransform.MapUid is not { } map)
            return;

        var origin = _transform.GetMapCoordinates(userTransform);
        var range = detector.Comp.Range;
        var bounds = Box2.CenteredAround(origin.Position, new Vector2(range * 2));

        _lookup.GetEntitiesIntersecting(origin.MapId, bounds, _nearby, LookupFlags.Uncontained);
        _iff.TryGetFactions(user, _operatorFactions);

        var hostileDetected = false;
        var decoyDetected = false;
        foreach (var target in _nearby)
        {
            if (target.Owner == user)
                continue;

            var position = _transform.GetMapCoordinates(target);
            if (!bounds.Contains(position.Position))
                continue;

            var contact = ClassifyContact(target, now);
            if (contact == Contact.None)
                continue;

            var sample = _transform.ToCoordinates(map, position);
            _blips.Add(new MCMotionDetectorBlip(GetNetCoordinates(sample), contact != Contact.Friendly));
            hostileDetected |= contact == Contact.Hostile;
            decoyDetected |= contact == Contact.Decoy;
        }

        var blips = _blips.ToArray();
        _nearby.Clear();
        _blips.Clear();

        SendScan(detector, user, session, blips);

        if (!hostileDetected && !decoyDetected)
            return;

        var detected = new MCMotionDetectorHostileDetectedEvent(user, DecoysOnly: !hostileDetected);
        RaiseLocalEvent(detector, ref detected);
    }

    private Contact ClassifyContact(Entity<MCMotionDetectorTargetComponent> target, TimeSpan now)
    {
        if (HasComp<XenoActiveInvisibleComponent>(target) || HasComp<MCModuleLokiCloakComponent>(target))
            return Contact.None;

        if (HasComp<MCLokiDecoyComponent>(target))
            return Contact.Decoy;

        if (target.Comp.LastMove is not { } moved || now - moved > MovementWindow)
            return Contact.None;

        if (HasComp<XenoComponent>(target))
            return _mobState.IsDead(target) ? Contact.None : Contact.Hostile;

        return _iff.TryGetFactions(target.Owner, _targetFactions) && _operatorFactions.Overlaps(_targetFactions)
            ? Contact.Friendly
            : Contact.Hostile;
    }

    private void SendScan(
        EntityUid detector,
        EntityUid user,
        ICommonSession session,
        MCMotionDetectorBlip[] blips)
    {
        var scan = new MCMotionDetectorScanEvent(GetNetEntity(detector), GetNetEntity(user), blips);
        RaiseNetworkEvent(scan, session);
    }

    private enum Contact : byte
    {
        None,
        Friendly,
        Hostile,
        Decoy,
    }
}
