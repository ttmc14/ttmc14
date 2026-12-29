using Content.Shared._MC.MarkerEye.Events;
using Content.Shared._MC.Particles;
using Content.Shared._MC.Vehicle.Driving.Components;
using Content.Shared._MC.Vehicle.Operated.Events;
using Content.Shared._RMC14.Stealth;
using Robust.Shared.Analyzers;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared._MC.Vehicle.Driving;

/// <summary>
/// Plays vehicle effects while an operator is present and the vehicle moves.
/// </summary>
public sealed partial class MCVehicleDrivingEffectsSystem : EntitySystem
{
    [Dependency] private INetManager _net = null!;
    [Dependency] private IGameTiming _timing = null!;
    [Dependency] private SharedAudioSystem _audio = null!;
    [Dependency] private SharedTransformSystem _transform = null!;
    [Dependency] private MCSharedParticleSystem _particles = null!;

    [SubscribeLocalEvent]
    private void OnRemoteControl(Entity<MCVehicleDrivingEffectsComponent> vehicle, ref MCMarkerEyeControlChangedEvent args)
    {
        if (!_net.IsClient)
            SetActive(vehicle, args.Active);
    }

    [SubscribeLocalEvent]
    private void OnOperatorChanged(Entity<MCVehicleDrivingEffectsComponent> vehicle, ref MCVehicleOperatedChangedEvent args)
    {
        if (!_net.IsClient)
            SetActive(vehicle, args.NewOperator is not null);
    }

    [SubscribeLocalEvent]
    private void OnMove(Entity<MCVehicleDrivingEffectsComponent> vehicle, ref MoveEvent args)
    {
        if (_net.IsClient || !vehicle.Comp.Active || args.ParentChanged || args.OnlyRotation)
            return;

        if (vehicle.Comp.SuppressMovementEffectsWhenInvisible && HasComp<EntityActiveInvisibleComponent>(vehicle))
            return;

        var backwards = _transform.ToMapCoordinates(args.OldPosition).Position -
                        _transform.ToMapCoordinates(args.NewPosition).Position;
        var distance = backwards.LengthSquared();
        if (distance <= 0f || distance > vehicle.Comp.MaxMoveDistance * vehicle.Comp.MaxMoveDistance)
            return;

        var now = _timing.CurTime;
        if (vehicle.Comp.MovementParticles is { } effect && now >= vehicle.Comp.NextParticles)
        {
            vehicle.Comp.NextParticles = now + vehicle.Comp.ParticleInterval;
            _particles.PlayAtEntity(effect, vehicle, backwards.ToWorldAngle());
        }

        if (vehicle.Comp.MovementSound is { } sound && now >= vehicle.Comp.NextSound)
        {
            vehicle.Comp.NextSound = now + vehicle.Comp.MovementSoundInterval;
            _audio.PlayPvs(sound, vehicle);
        }
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<MCVehicleDrivingEffectsComponent> vehicle, ref ComponentShutdown args)
    {
        if (!_net.IsClient)
            SetActive(vehicle, false);
    }

    private void SetActive(Entity<MCVehicleDrivingEffectsComponent> vehicle, bool active)
    {
        if (vehicle.Comp.Active == active)
            return;

        vehicle.Comp.Active = active;
        if (!active)
        {
            vehicle.Comp.IdleStream = _audio.Stop(vehicle.Comp.IdleStream);
            return;
        }

        _audio.PlayPvs(vehicle.Comp.StartSound, vehicle);
        if (vehicle.Comp.IdleSound is { } idle)
            vehicle.Comp.IdleStream = _audio.PlayPvs(idle, vehicle, idle.Params.WithLoop(true))?.Entity;
    }
}
