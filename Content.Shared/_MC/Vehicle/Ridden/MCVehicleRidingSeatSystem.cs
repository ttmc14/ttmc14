using Content.Shared._MC.Vehicle.Ridden.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.Cuffs.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Standing;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Vehicle.Ridden;

/// <summary>
/// Checks whether riders can board and dismounts drivers who lose control of the bike.
/// </summary>
public sealed class MCVehicleRidingSeatSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly SharedBodySystem _body = null!;
    [Dependency] private readonly SharedBuckleSystem _buckle = null!;
    [Dependency] private readonly SharedHandsSystem _hands = null!;
    [Dependency] private readonly MobStateSystem _mobState = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;
    [Dependency] private readonly SharedPhysicsSystem _physics = null!;
    [Dependency] private readonly MCVehicleSidecarSystem _sidecars = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly IGameTiming _timing = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        SubscribeLocalEvent<MCVehicleRidingSeatComponent, StrapAttemptEvent>(OnStrapAttempt);
        SubscribeLocalEvent<MCVehicleRidingSeatComponent, StrappedEvent>(OnStrapped);
        SubscribeLocalEvent<MCVehicleRidingSeatComponent, UnstrappedEvent>(OnUnstrapped);
        SubscribeLocalEvent<MCVehicleRidingSeatComponent, MoveEvent>(OnSeatMoved);
        SubscribeLocalEvent<MCVehicleMountedRiderComponent, UnbuckledEvent>(OnRiderUnbuckled);
        SubscribeLocalEvent<MCVehicleMountedRiderComponent, ComponentShutdown>(OnRiderShutdown);
        SubscribeLocalEvent<MCVehicleMountedRiderComponent, PreventCollideEvent>(OnRiderCollide);
        SubscribeLocalEvent<MCVehicleDriverBalanceComponent, BodyPartRemovedEvent>(OnPartRemoved);
        SubscribeLocalEvent<MCVehicleDriverBalanceComponent, MobStateChangedEvent>(OnStateChanged);
        SubscribeLocalEvent<MCVehicleDriverBalanceComponent, DownedEvent>(OnDowned);
    }

    private void OnStrapAttempt(Entity<MCVehicleRidingSeatComponent> seat, ref StrapAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (args.Strap.Comp.BuckledEntities.Count > 0)
        {
            args.Cancelled = true;
            return;
        }

        var rider = args.Buckle.Owner;
        if (!_mobState.IsIncapacitated(rider) && HasRidingLimbs(rider) &&
            (!seat.Comp.DriverSeat || CanGripControls(rider)))
            return;

        args.Cancelled = true;
        if (args.Popup && args.User is { } user)
            _popup.PopupClient(Loc.GetString("mc-vehicle-boarding-limbs"), seat, user);
    }

    private void OnStrapped(Entity<MCVehicleRidingSeatComponent> seat, ref StrappedEvent args)
    {
        UpdateRiderOffset(seat, args.Strap);

        if (TryComp<PhysicsComponent>(args.Buckle, out var body) &&
            body.BodyType is BodyType.Dynamic or BodyType.KinematicController)
        {
            var rider = EnsureComp<MCVehicleMountedRiderComponent>(args.Buckle);
            rider.PreviousBodyType = body.BodyType;
            Dirty(args.Buckle, rider);

            // Physical contacts must not push the rider out of the seat.
            _physics.ResetDynamics(args.Buckle, body);
            _physics.SetBodyType(args.Buckle, BodyType.Kinematic, body: body);
        }

        if (_net.IsServer && seat.Comp.DriverSeat)
            EnsureComp<MCVehicleDriverBalanceComponent>(args.Buckle);
    }

    private void OnSeatMoved(Entity<MCVehicleRidingSeatComponent> seat, ref MoveEvent args)
    {
        if (_timing.ApplyingState)
            return;

        if (!seat.Comp.DriverSeat)
        {
            // The bike already interpolates its turn. Do not let the child drift along a second path.
            if (_net.IsClient && args.Component.ActivelyLerping && !args.ParentChanged)
                _sidecars.AlignSeat(seat, args.Component);

            return;
        }

        if (args.OldRotation == args.NewRotation && !args.ParentChanged)
            return;

        if (TryComp<StrapComponent>(seat, out var driverStrap) && driverStrap.BuckledEntities.Count > 0)
            UpdateRiderOffset(seat, (seat, driverStrap));

        if (_sidecars.GetSeat(seat) is not { } passengerSeat ||
            !TryComp(passengerSeat, out TransformComponent? transform))
            return;

        _sidecars.AlignSeat(passengerSeat, transform);
        if (TryComp<MCVehicleRidingSeatComponent>(passengerSeat, out var passenger) &&
            TryComp<StrapComponent>(passengerSeat, out var passengerStrap) && passengerStrap.BuckledEntities.Count > 0)
        {
            UpdateRiderOffset((passengerSeat, passenger), (passengerSeat, passengerStrap));
        }
    }

    private void UpdateRiderOffset(Entity<MCVehicleRidingSeatComponent> seat, Entity<StrapComponent> strap)
    {
        var seatTransform = Transform(seat);
        var bikeRotation = _transform.GetWorldRotation(seat.Comp.DriverSeat ? seat.Owner : seatTransform.ParentUid);
        var facing = MCVehicleSidecarSystem.GetBikeFacing(bikeRotation);
        if (!seat.Comp.RiderOffsets.TryGetValue(facing, out var facingOffset))
            return;

        var localOffset = (-bikeRotation).RotateVec(facingOffset);
        if (!seat.Comp.DriverSeat)
            localOffset = (-seatTransform.LocalRotation).RotateVec(localOffset - seatTransform.LocalPosition);

        _buckle.SetBuckleOffset(strap, localOffset);
    }

    private void OnUnstrapped(Entity<MCVehicleRidingSeatComponent> seat, ref UnstrappedEvent args)
    {
        if (_net.IsClient || !seat.Comp.DriverSeat)
            return;

        RemComp<MCVehicleDriverBalanceComponent>(args.Buckle);
    }

    private void OnRiderUnbuckled(Entity<MCVehicleMountedRiderComponent> rider, ref UnbuckledEvent args)
    {
        RemComp<MCVehicleMountedRiderComponent>(rider);
    }

    private void OnRiderShutdown(Entity<MCVehicleMountedRiderComponent> rider, ref ComponentShutdown args)
    {
        if (_timing.ApplyingState || TerminatingOrDeleted(rider) ||
            !TryComp<PhysicsComponent>(rider, out var body) || body.BodyType != BodyType.Kinematic)
            return;

        _physics.SetBodyType(rider, rider.Comp.PreviousBodyType, body: body);
    }

    private void OnRiderCollide(Entity<MCVehicleMountedRiderComponent> rider, ref PreventCollideEvent args)
    {
        if (args.OurFixture.Hard && args.OtherFixture.Hard && !HasComp<ProjectileComponent>(args.OtherEntity))
            args.Cancelled = true;
    }

    private void OnPartRemoved(Entity<MCVehicleDriverBalanceComponent> rider, ref BodyPartRemovedEvent args)
    {
        if (_net.IsClient || args.Part.Comp.PartType is not (BodyPartType.Arm or BodyPartType.Leg) ||
            HasRidingLimbs(rider))
            return;

        _buckle.Unbuckle(rider.Owner, null);
    }

    private void OnStateChanged(Entity<MCVehicleDriverBalanceComponent> rider, ref MobStateChangedEvent args)
    {
        if (_net.IsClient || !_mobState.IsIncapacitated(rider))
            return;

        _buckle.Unbuckle(rider.Owner, null);
    }

    private void OnDowned(Entity<MCVehicleDriverBalanceComponent> rider, ref DownedEvent args)
    {
        if (_net.IsServer)
            _buckle.Unbuckle(rider.Owner, null);
    }

    private bool HasRidingLimbs(EntityUid rider) =>
        _body.BodyHasPartType(rider, BodyPartType.Arm) && _body.BodyHasPartType(rider, BodyPartType.Leg);

    private bool CanGripControls(EntityUid rider) =>
        _hands.CountFreeHands(rider) > 0 &&
        (!TryComp<CuffableComponent>(rider, out var cuffs) || cuffs.CuffedHandCount == 0);
}
