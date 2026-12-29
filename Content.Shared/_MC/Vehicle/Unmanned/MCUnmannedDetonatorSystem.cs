using Content.Shared._MC.MarkerEye.Events;
using Content.Shared._MC.Vehicle.Unmanned.Components;
using Content.Shared._MC.Vehicle.Unmanned.Events;
using Content.Shared.DoAfter;
using Content.Shared.Explosion.Components;
using Content.Shared.Explosion.EntitySystems;
using Content.Shared.Movement.Systems;
using Robust.Shared.Analyzers;
using Robust.Shared.Containers;
using Robust.Shared.Network;

namespace Content.Shared._MC.Vehicle.Unmanned;

/// <summary>
/// Arms a mounted charge and fires the module's configured explosion when arming completes.
/// </summary>
public sealed partial class MCUnmannedDetonatorSystem : EntitySystem
{
    [Dependency] private INetManager _net = null!;
    [Dependency] private MCUnmannedMountSystem _mounts = null!;
    [Dependency] private SharedDoAfterSystem _doAfter = null!;
    [Dependency] private SharedExplosionSystem _explosions = null!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = null!;

    [SubscribeLocalEvent]
    private void OnDetonate(Entity<MCUnmannedDetonatorComponent> module, ref MCUnmannedDetonateEvent args)
    {
        var vehicle = args.Performer;
        if (_net.IsClient || args.Handled || module.Comp.Pending is not null || !CanDetonate(module, vehicle))
            return;

        var work = new DoAfterArgs(EntityManager, vehicle, module.Comp.DetonationDelay,
            new MCUnmannedDetonateDoAfterEvent(), module);
        if (!_doAfter.TryStartDoAfter(work, out var id))
            return;

        args.Handled = true;
        if (!_doAfter.IsRunning(id))
            return;

        module.Comp.Pending = id;
        RaiseDetonationStarted(vehicle);
        _movementSpeed.RefreshMovementSpeedModifiers(vehicle);
    }

    [SubscribeLocalEvent]
    private void OnRefreshMovement(
        Entity<MCUnmannedDetonatorComponent> module,
        ref MCUnmannedModuleRefreshMovementEvent args)
    {
        if (module.Comp.Pending?.Uid == args.Vehicle)
        {
            var multiplier = module.Comp.ArmingSpeedMultiplier;
            args.Modifiers.ModifySpeed(multiplier, multiplier);
        }
    }

    [SubscribeLocalEvent]
    private void OnArmed(Entity<MCUnmannedDetonatorComponent> module, ref MCUnmannedDetonateDoAfterEvent args)
    {
        if (_net.IsClient)
            return;

        var pending = module.Comp.Pending;
        if (pending is not null && pending != args.DoAfter.Id)
            return;

        module.Comp.Pending = null;
        var vehicle = args.User;
        if (pending is not null && !TerminatingOrDeleted(vehicle))
            _movementSpeed.RefreshMovementSpeedModifiers(vehicle);

        if (args.Cancelled || args.Handled || !CanDetonate(module, vehicle))
            return;

        args.Handled = true;
        if (pending is null)
            RaiseDetonationStarted(vehicle);

        if (module.Comp.ReleaseControl)
        {
            var ev = new MCMarkerEyeEndControlEvent();
            RaiseLocalEvent(vehicle, ref ev);
        }

        _explosions.TriggerExplosive(module, user: vehicle);
        if (module.Comp.DestroyVehicle)
            QueueDel(vehicle);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<MCUnmannedDetonatorComponent> module, ref EntGotRemovedFromContainerMessage args)
    {
        CancelArming(module);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<MCUnmannedDetonatorComponent> module, ref ComponentShutdown args)
    {
        CancelArming(module);
    }

    private void CancelArming(Entity<MCUnmannedDetonatorComponent> module)
    {
        if (_net.IsClient || module.Comp.Pending is not { } pending)
            return;

        module.Comp.Pending = null;
        if (_doAfter.IsRunning(pending))
            _doAfter.Cancel(pending);

        if (!TerminatingOrDeleted(pending.Uid))
            _movementSpeed.RefreshMovementSpeedModifiers(pending.Uid);
    }

    private bool CanDetonate(EntityUid module, EntityUid vehicle) =>
        !TerminatingOrDeleted(module) && !TerminatingOrDeleted(vehicle) &&
        !EntityManager.IsQueuedForDeletion(module) && !EntityManager.IsQueuedForDeletion(vehicle) &&
        HasComp<ExplosiveComponent>(module) && _mounts.TryGetMount(module, out var mountedVehicle, out _) &&
        mountedVehicle == vehicle;

    private void RaiseDetonationStarted(EntityUid vehicle)
    {
        var ev = new MCUnmannedDetonationStartedEvent();
        RaiseLocalEvent(vehicle, ref ev);
    }
}
