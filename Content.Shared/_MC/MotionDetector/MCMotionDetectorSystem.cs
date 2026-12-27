using System.Diagnostics.CodeAnalysis;
using Content.Shared._MC.MotionDetector.Components;
using Content.Shared._MC.MotionDetector.Events;
using Content.Shared._RMC14.Attachable.Events;
using Content.Shared._RMC14.Attachable.Systems;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Shared._MC.MotionDetector;

/// <summary>
/// Tracks who operates each tactical sensor and schedules its scans.
/// </summary>
public sealed partial class MCMotionDetectorSystem : EntitySystem
{
    [Dependency] private SharedAppearanceSystem _appearance = null!;
    [Dependency] private SharedHandsSystem _hands = null!;
    [Dependency] private MobStateSystem _mobState = null!;
    [Dependency] private INetManager _net = null!;
    [Dependency] private IGameTiming _timing = null!;

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<MCMotionDetectorComponent>();
        while (query.MoveNext(out var uid, out var component))
        {
            if (component.Operator is not { } user || now < component.NextScan)
                continue;

            var detector = new Entity<MCMotionDetectorComponent>(uid, component);
            component.NextScan = now + component.ScanInterval;

            if (!TryGetOperatorSession(detector, user, out var session))
            {
                if (component.MountedOn is null || TerminatingOrDeleted(user))
                {
                    SetOperator(detector, null);
                    continue;
                }

                SetScanning(detector, false);
                continue;
            }

            SetScanning(detector, true);
            Scan(detector, user, session, now);
        }
    }

    private bool TryGetOperatorSession(
        Entity<MCMotionDetectorComponent> detector,
        EntityUid user,
        [NotNullWhen(true)] out ICommonSession? session)
    {
        session = null;
        if (!_mobState.IsAlive(user) || !TryComp<ActorComponent>(user, out var actor))
            return false;

        if (!CanOperate(detector, user))
            return false;

        session = actor.PlayerSession;
        return true;
    }

    private bool CanOperate(Entity<MCMotionDetectorComponent> detector, EntityUid user)
    {
        var allowed = _hands.IsHolding(user, detector.Comp.MountedOn ?? detector.Owner);
        var ev = new MCMotionDetectorCanOperateEvent(user, allowed);
        RaiseLocalEvent(detector, ref ev);
        return ev.Allowed;
    }

    [SubscribeLocalEvent]
    private void OnUseInHand(Entity<MCMotionDetectorComponent> detector, ref UseInHandEvent args)
    {
        if (args.Handled || !_hands.IsHolding(args.User, detector.Owner) || !CanOperate(detector, args.User))
            return;

        args.Handled = true;
        TogglePortableDetector(detector, args.User);
    }

    [SubscribeLocalEvent(before: [typeof(AttachableToggleableSystem)])]
    private void OnActivateInWorld(Entity<MCMotionDetectorComponent> detector, ref ActivateInWorldEvent args)
    {
        if (args.Handled || detector.Comp.MountedOn is not null ||
            Transform(detector).ParentUid != args.User || !CanOperate(detector, args.User))
            return;

        args.Handled = true;
        TogglePortableDetector(detector, args.User);
    }

    private void TogglePortableDetector(Entity<MCMotionDetectorComponent> detector, EntityUid user)
    {
        if (TryToggleOperator(detector, user, out _))
            detector.Comp.NextScan = _timing.CurTime;
    }

    [SubscribeLocalEvent]
    private void OnRemovedFromOperator(
        Entity<MCMotionDetectorComponent> detector,
        ref EntGotRemovedFromContainerMessage args)
    {
        if (_net.IsClient || detector.Comp.Operator is not { } user || args.Container.Owner != user)
            return;

        // A transfer removes the item from its old slot before inserting it into the new one.
        QueueLocalEvent(new MCMotionDetectorOperatorRecheckEvent(detector, user));
    }

    [SubscribeLocalEvent]
    private void OnInsertedIntoContainer(
        Entity<MCMotionDetectorComponent> detector,
        ref EntGotInsertedIntoContainerMessage args)
    {
        if (_net.IsClient || detector.Comp.Operator is not { } user || CanOperate(detector, user))
            return;

        SetOperator(detector, null);
    }

    [SubscribeLocalEvent]
    private void OnOperatorRecheck(MCMotionDetectorOperatorRecheckEvent args)
    {
        if (_net.IsClient || !TryComp<MCMotionDetectorComponent>(args.Detector, out var component) ||
            component.Operator != args.User)
            return;

        var detector = new Entity<MCMotionDetectorComponent>(args.Detector, component);
        if (!CanOperate(detector, args.User))
            SetOperator(detector, null);
    }

    [SubscribeLocalEvent]
    private void OnAttachmentChanged(Entity<MCMotionDetectorComponent> detector, ref AttachableAlteredEvent args)
    {
        if (_net.IsClient)
            return;

        switch (args.Alteration)
        {
            case AttachableAlteredType.Activated:
                if (args.User is { } user && _hands.IsHolding(user, args.Holder))
                {
                    detector.Comp.MountedOn = args.Holder;
                    if (TrySetOperator(detector, user))
                    {
                        detector.Comp.NextScan = _timing.CurTime;
                        RaiseToggled(detector, user, enabled: true);
                    }
                }
                break;

            case AttachableAlteredType.Attached:
                SetOperator(detector, null);
                detector.Comp.MountedOn = args.Holder;
                break;

            case AttachableAlteredType.Detached:
            case AttachableAlteredType.DetachedDeactivated:
                SetOperator(detector, null);
                detector.Comp.MountedOn = null;
                break;

            case AttachableAlteredType.Deactivated:
                SetOperator(detector, null);
                if (args.User is { } operatorUid && _hands.IsHolding(operatorUid, args.Holder))
                    RaiseToggled(detector, operatorUid, enabled: false);
                break;

            case AttachableAlteredType.Interrupted:
                SetOperator(detector, null);
                break;
        }
    }

    [SubscribeLocalEvent]
    private void OnWeaponEquipped(
        Entity<MCMotionDetectorComponent> detector,
        ref AttachableRelayedEvent<GotEquippedHandEvent> args)
    {
        if (_net.IsClient || detector.Comp.MountedOn != args.Holder || detector.Comp.Operator != args.Args.User)
            return;

        detector.Comp.NextScan = _timing.CurTime;
    }

    [SubscribeLocalEvent]
    private void OnWeaponUnequipped(
        Entity<MCMotionDetectorComponent> detector,
        ref AttachableRelayedEvent<GotUnequippedHandEvent> args)
    {
        if (_net.IsClient || detector.Comp.MountedOn != args.Holder || detector.Comp.Operator != args.Args.User)
            return;

        SetScanning(detector, false);
    }

    [SubscribeLocalEvent]
    private void OnParentChanged(Entity<MCMotionDetectorComponent> detector, ref EntParentChangedMessage args)
    {
        if (_net.IsClient || detector.Comp.MountedOn is not { } holder || args.Transform.ParentUid == holder)
            return;

        detector.Comp.MountedOn = null;
        SetOperator(detector, null);
    }

    [SubscribeLocalEvent]
    private void OnDetectorShutdown(Entity<MCMotionDetectorComponent> detector, ref ComponentShutdown args)
    {
        if (_net.IsClient)
            return;

        SetOperator(detector, null);
    }

    /// <summary>
    /// Gets the current operator of the detector, if it is enabled.
    /// </summary>
    public EntityUid? GetOperator(EntityUid detector) =>
        TryComp<MCMotionDetectorComponent>(detector, out var component) ? component.Operator : null;

    /// <summary>
    /// Switches the detector on or off for the user and raises its manual toggle event on success.
    /// </summary>
    public bool TryToggleOperator(EntityUid detector, EntityUid user, out bool enabled)
    {
        enabled = false;
        if (_net.IsClient || !_mobState.IsAlive(user))
            return false;

        enabled = GetOperator(detector) != user;
        if (!TrySetOperator(detector, enabled ? user : null))
            return false;

        RaiseToggled(detector, user, enabled);
        return true;
    }

    private void RaiseToggled(EntityUid detector, EntityUid user, bool enabled)
    {
        var ev = new MCMotionDetectorToggledEvent(user, enabled);
        RaiseLocalEvent(detector, ref ev);
    }

    /// <summary>
    /// Enables the detector for a valid operator or disables it when the operator is null.
    /// The existing scan deadline is preserved.
    /// </summary>
    public bool TrySetOperator(EntityUid detector, EntityUid? user)
    {
        if (_net.IsClient || !TryComp<MCMotionDetectorComponent>(detector, out var component))
            return false;

        var entity = new Entity<MCMotionDetectorComponent>(detector, component);
        if (user is { } operatorUid && (!_mobState.IsAlive(operatorUid) || !CanOperate(entity, operatorUid)))
            return false;

        SetOperator(entity, user);
        return true;
    }

    private void SetOperator(Entity<MCMotionDetectorComponent> detector, EntityUid? user)
    {
        var component = detector.Comp;
        if (component.Operator == user)
            return;

        SetScanning(detector, false);

        component.Operator = user;
        var ev = new MCMotionDetectorOperatorChangedEvent(user);
        RaiseLocalEvent(detector, ref ev);
    }

    private void SetScanning(Entity<MCMotionDetectorComponent> detector, bool scanning)
    {
        if (detector.Comp.Scanning == scanning)
            return;

        detector.Comp.Scanning = scanning;

        if (!TerminatingOrDeleted(detector) && TryComp<AppearanceComponent>(detector, out var appearance))
            _appearance.SetData(detector, MCMotionDetectorVisuals.Scanning, scanning, appearance);

        if (!scanning && detector.Comp.Operator is { } user && TryComp<ActorComponent>(user, out var actor))
            SendScan(detector, user, actor.PlayerSession, []);
    }
}
