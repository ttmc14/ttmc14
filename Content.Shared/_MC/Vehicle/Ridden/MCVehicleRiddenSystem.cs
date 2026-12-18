using Content.Shared._MC.Mob.Movement;
using Content.Shared._MC.Particles;
using Content.Shared._MC.Vehicle.Operated;
using Content.Shared._MC.Vehicle.Operated.Events;
using Content.Shared._MC.Vehicle.Ridden.Components;
using Content.Shared.ActionBlocker;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared._MC.Vehicle.Ridden;

public sealed partial class MCVehicleRiddenSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly INetManager _net = null!;

    [Dependency] private readonly ActionBlockerSystem _actionBlocker = null!;
    [Dependency] private readonly SharedAudioSystem _audio = null!;
    [Dependency] private readonly MCSharedParticleSystem _particles = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly SharedVirtualItemSystem _virtualItem = null!;
    [Dependency] private readonly MCVehicleOperatedSystem _vehicleOperated = null!;
    [Dependency] private readonly MCVehicleSidecarSystem _sidecar = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCVehicleRiddenComponent, MCVehicleOperatedChangedEvent>(OnOperatedChanged);
        SubscribeLocalEvent<MCVehicleRiddenComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<MCVehicleRiddenComponent, MCMobStepEvent>(OnStep);
        SubscribeLocalEvent<MCVehicleRiddenComponent, MoveEvent>(OnMove);
        SubscribeLocalEvent<MCVehicleRiddenComponent, MoveInputEvent>(OnMoveInput);

        SubscribeLocalEvent<MCVehicleRiddenComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<MCVehicleRiddenComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<MCVehicleRiddenComponent, UpdateCanMoveEvent>(OnCanMove);
    }

    private void OnExamined(Entity<MCVehicleRiddenComponent> entity, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var fuelPercent = entity.Comp.Fuel / entity.Comp.FuelMax * 100f;

        var message = new FormattedMessage();
        message.AddMarkupOrThrow(Loc.GetString("mc-vehicle-fuel-examine", ("fuel", fuelPercent.ToString("0.0"))));
        args.PushMessage(message);
    }

    private void OnOperatedChanged(
        Entity<MCVehicleRiddenComponent> entity,
        ref MCVehicleOperatedChangedEvent args)
    {
        entity.Comp.Operated = args.NewOperator != null;
        DirtyField(entity, entity.Comp, nameof(MCVehicleRiddenComponent.Operated));

        if (args.NewOperator is { } newOperator)
            AddVirtualHands(entity, newOperator);

        if (args.OldOperator is { } oldOperator)
            RemoveVirtualHands(entity, oldOperator);

        if (_net.IsClient)
            return;

        if (!entity.Comp.Operated)
        {
            StopEngineSound(entity);
            return;
        }

        if (args.OldOperator is null && entity.Comp.Fuel > 0f)
            StartEngineSound(entity);
    }

    private void OnShutdown(Entity<MCVehicleRiddenComponent> entity, ref ComponentShutdown args)
    {
        if (_net.IsServer)
            StopEngineSound(entity);

        if (!_vehicleOperated.TryGetOperator(entity.Owner, out var operatorEntity))
            return;

        RemoveVirtualHands(entity, operatorEntity);
    }

    private void OnStep(Entity<MCVehicleRiddenComponent> entity, ref MCMobStepEvent args)
    {
        if (!entity.Comp.Operated)
            return;

        if (entity.Comp.Fuel <= 0)
            return;

        if (_net.IsServer && entity.Comp.EffectEngineSoundNext <= _timing.CurTime)
        {
            var sound = entity.Comp.EffectSoundEngine;
            var pitch = args.Sprinting ? 1.12f : 0.94f;
            _audio.PlayPvs(sound, entity, sound.Params.WithPitchScale(pitch).WithVariation(0.07f));
            entity.Comp.EffectEngineSoundNext = _timing.CurTime + entity.Comp.EffectEngineSoundInterval;
        }
    }

    private void OnMove(Entity<MCVehicleRiddenComponent> entity, ref MoveEvent args)
    {
        if (_net.IsClient || !entity.Comp.Operated || entity.Comp.Fuel <= 0f ||
            args.ParentChanged || args.OnlyRotation)
            return;

        var position = _transform.ToMapCoordinates(args.NewPosition);
        var previous = _transform.ToMapCoordinates(args.OldPosition);
        var backwards = previous.Position - position.Position;
        var distanceSquared = backwards.LengthSquared();
        if (distanceSquared <= 0f || distanceSquared > 1f)
            return;

        PlayDrivingEffect(entity, backwards.ToWorldAngle());

        // A diagonal crossing costs one tile of fuel, just like an orthogonal crossing.
        var localDelta = args.NewPosition.Position - args.OldPosition.Position;
        ConsumeFuel(entity, float.Max(float.Abs(localDelta.X), float.Abs(localDelta.Y)));
    }

    private void PlayDrivingEffect(Entity<MCVehicleRiddenComponent> entity, Angle direction)
    {
        if (entity.Comp.DrivingEffect is not { } effect || _timing.CurTime < entity.Comp.NextDrivingEffect)
            return;

        _particles.PlayAtEntity(effect, entity, direction);
        entity.Comp.NextDrivingEffect = _timing.CurTime + entity.Comp.DrivingEffectInterval;
    }

    private void OnCanMove(Entity<MCVehicleRiddenComponent> entity, ref UpdateCanMoveEvent args)
    {
        if (entity.Comp.Fuel <= 0)
            args.Cancel();
    }


    private void OnMoveInput(Entity<MCVehicleRiddenComponent> entity, ref MoveInputEvent args)
    {
        if (_net.IsClient || entity.Comp.Fuel > 0f || !args.HasDirectionalMovement ||
            _timing.CurTime < entity.Comp.NextEmptyFuelWarning)
            return;

        WarnDriverAboutEmptyTank(entity);
    }

    private void WarnDriverAboutEmptyTank(Entity<MCVehicleRiddenComponent> entity)
    {
        if (!_vehicleOperated.TryGetOperator(entity.Owner, out var driver))
            return;

        _popup.PopupEntity(Loc.GetString("mc-vehicle-fuel-empty"), entity, driver, PopupType.SmallCaution);
        entity.Comp.NextEmptyFuelWarning = _timing.CurTime + TimeSpan.FromSeconds(1);
    }

    private void ConsumeFuel(Entity<MCVehicleRiddenComponent> entity, float distance)
    {
        entity.Comp.PendingFuelUse += entity.Comp.FuelCost * distance;
        var consumed = float.Floor(entity.Comp.PendingFuelUse);
        if (consumed <= 0f)
            return;

        entity.Comp.PendingFuelUse -= consumed;
        var previousFuel = entity.Comp.Fuel;
        entity.Comp.Fuel = float.Max(0f, previousFuel - consumed);
        DirtyField(entity, entity.Comp, nameof(MCVehicleRiddenComponent.Fuel));

        var lowFuel = entity.Comp.FuelMax * entity.Comp.LowFuelFraction;
        if (previousFuel > lowFuel && entity.Comp.Fuel <= lowFuel)
        {
            var percent = entity.Comp.Fuel / entity.Comp.FuelMax;
            var message = Loc.GetString("mc-vehicle-fuel-low", ("fuel", percent.ToString("P0")));
            if (_vehicleOperated.TryGetOperator(entity.Owner, out var driver))
                _popup.PopupEntity(message, entity, driver, PopupType.SmallCaution);

            if (_sidecar.GetPassenger(entity) is { } passenger)
                _popup.PopupEntity(message, entity, passenger, PopupType.SmallCaution);
        }

        if (entity.Comp.Fuel == 0f)
        {
            entity.Comp.PendingFuelUse = 0f;
            _actionBlocker.UpdateCanMove(entity);
            StopEngineSound(entity);
            WarnDriverAboutEmptyTank(entity);
        }
    }

    private void StartEngineSound(Entity<MCVehicleRiddenComponent> entity)
    {
        _audio.PlayPvs(entity.Comp.EffectSoundStartup, entity);
        if (entity.Comp.EffectSoundIdle is { } idle)
            entity.Comp.EffectSoundIdleEntity = _audio.PlayPvs(idle, entity, idle.Params.WithLoop(true))?.Entity;
    }

    private void StopEngineSound(Entity<MCVehicleRiddenComponent> entity)
    {
        entity.Comp.EffectSoundIdleEntity = _audio.Stop(entity.Comp.EffectSoundIdleEntity);
    }

    private void AddVirtualHands(
        Entity<MCVehicleRiddenComponent> vehicle,
        EntityUid operatorUid)
    {
        for (var i = 0; i < vehicle.Comp.HandsRequired; i++)
        {
            _virtualItem.TrySpawnVirtualItemInHand(
                vehicle,
                operatorUid,
                out var virtualItem,
                true);

            if (virtualItem is not { } item)
                continue;

            EnsureComp<UnremoveableComponent>(item);
        }
    }

    private void RemoveVirtualHands(
        Entity<MCVehicleRiddenComponent> vehicle,
        EntityUid operatorUid)
    {
        _virtualItem.DeleteInHandsMatching(operatorUid, vehicle);
    }
}
