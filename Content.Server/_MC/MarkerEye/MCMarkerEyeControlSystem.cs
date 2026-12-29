using Content.Server._MC.MarkerEye.Components;
using Content.Server.Mind;
using Content.Shared._MC.MarkerEye.Events;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Analyzers;
using Robust.Shared.Containers;
using Robust.Shared.Player;

namespace Content.Server._MC.MarkerEye;

/// <summary>
/// Temporarily attaches a player to a MarkerEye target so its normal input and actions work.
/// </summary>
public sealed partial class MCMarkerEyeControlSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _containers = null!;
    [Dependency] private MindSystem _minds = null!;
    [Dependency] private MobStateSystem _mobState = null!;

    /// <summary>
    /// Checks whether the target has opted in and is free to receive a remote operator.
    /// </summary>
    public bool IsAvailable(EntityUid target) =>
        TryComp<MCMarkerEyeControlTargetComponent>(target, out var control) &&
        control.Operator is null && !TerminatingOrDeleted(target) &&
        !_containers.IsEntityOrParentInContainer(target) &&
        !HasComp<ActorComponent>(target) && !HasComp<VisitingMindComponent>(target) &&
        !_minds.TryGetMind(target, out _, out _);

    /// <summary>
    /// Gives the operator temporary control while the mind retains ownership of its original body.
    /// </summary>
    /// <returns>Whether the operator's session was attached to the target.</returns>
    public bool TryStartControl(EntityUid user, EntityUid target)
    {
        if (user == target || !IsAvailable(target) || _mobState.IsIncapacitated(user) ||
            !TryComp<MCMarkerEyeControlTargetComponent>(target, out var control) ||
            !TryComp<ActorComponent>(user, out var actor) ||
            !_minds.TryGetMind(user, out var mindId, out var mind) ||
            mind.OwnedEntity != user || mind.VisitingEntity is not null)
            return false;

        var session = actor.PlayerSession;
        _minds.Visit(mindId, target, mind);
        if (mind.VisitingEntity != target)
            return false;

        if (session.AttachedEntity != target)
        {
            _minds.UnVisit(mindId, mind);
            return false;
        }

        control.Operator = user;
        control.Mind = mindId;
        EnsureComp<MCMarkerEyeControllerComponent>(user).Target = target;
        var ev = new MCMarkerEyeControlChangedEvent(user, true);
        RaiseLocalEvent(target, ref ev);
        return true;
    }

    /// <summary>
    /// Releases remote control and returns the player to their body when available.
    /// </summary>
    public void StopControl(EntityUid? target)
    {
        if (target is { } uid && TryComp<MCMarkerEyeControlTargetComponent>(uid, out var control))
            StopControl((uid, control));
    }

    private void StopControl(Entity<MCMarkerEyeControlTargetComponent> target)
    {
        if (target.Comp.Mind is { } mindId &&
            TryComp<MindComponent>(mindId, out var mind) && mind.VisitingEntity == target.Owner)
            _minds.UnVisit(mindId, mind);

        ClearControl(target);
    }

    private void ClearControl(Entity<MCMarkerEyeControlTargetComponent> target)
    {
        if (target.Comp.Operator is not { } user)
            return;

        target.Comp.Operator = null;
        target.Comp.Mind = null;
        if (TryComp<MCMarkerEyeControllerComponent>(user, out var controller) && controller.Target == target.Owner)
        {
            controller.Target = null;
            RemCompDeferred(user, controller);
        }

        if (TerminatingOrDeleted(target))
            return;

        var ev = new MCMarkerEyeControlChangedEvent(user, false);
        RaiseLocalEvent(target, ref ev);
    }

    [SubscribeLocalEvent]
    private void OnUnvisited(Entity<MCMarkerEyeControlTargetComponent> target, ref MindUnvisitedMessage args) =>
        ClearControl(target);

    [SubscribeLocalEvent]
    private void OnDetached(Entity<MCMarkerEyeControlTargetComponent> target, ref PlayerDetachedEvent args) =>
        StopControl(target);

    [SubscribeLocalEvent]
    private void OnEndControl(Entity<MCMarkerEyeControlTargetComponent> target, ref MCMarkerEyeEndControlEvent args) =>
        StopControl(target);

    [SubscribeLocalEvent]
    private void OnTargetShutdown(Entity<MCMarkerEyeControlTargetComponent> target, ref ComponentShutdown args) =>
        StopControl(target);

    [SubscribeLocalEvent]
    private void OnStateChanged(Entity<MCMarkerEyeControllerComponent> controller, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Alive)
            StopControl(controller.Comp.Target);
    }

    [SubscribeLocalEvent(before: [typeof(MindSystem)])]
    private void OnOperatorDeleted(Entity<MCMarkerEyeControllerComponent> controller, ref EntityTerminatingEvent args) =>
        StopControl(controller.Comp.Target);

    [SubscribeLocalEvent]
    private void OnControllerShutdown(Entity<MCMarkerEyeControllerComponent> controller, ref ComponentShutdown args) =>
        StopControl(controller.Comp.Target);
}
