using System.Diagnostics.CodeAnalysis;
using Content.Shared._MC.Vehicle.Ridden.Components;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Tools;
using Content.Shared.Tools.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Vehicle.Ridden;

/// <summary>
/// Installs a sidecar on an unoccupied motorbike and manages its passenger seat.
/// </summary>
public sealed class MCVehicleSidecarSystem : EntitySystem
{
    private const string SidecarSlot = "motorbike-sidecar";
    private static readonly ProtoId<ToolQualityPrototype> WrenchQuality = "Anchoring";

    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly SharedBuckleSystem _buckle = null!;
    [Dependency] private readonly SharedContainerSystem _containers = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly SharedHandsSystem _hands = null!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;
    [Dependency] private readonly SharedToolSystem _tools = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        SubscribeLocalEvent<MCVehicleSidecarMountComponent, InteractUsingEvent>(OnInteractUsing,
            before: [typeof(MCVehicleRiddenSystem)]);
        SubscribeLocalEvent<MCVehicleSidecarMountComponent, MCVehicleSidecarDoAfterEvent>(OnRefitComplete);
        SubscribeLocalEvent<MCVehicleSidecarMountComponent, EntRemovedFromContainerMessage>(OnPartRemoved);
        SubscribeLocalEvent<MCVehicleSidecarMountComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<MCVehicleSidecarMountComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
    }

    /// <summary>
    /// Returns the attached sidecar seat, if any.
    /// </summary>
    public EntityUid? GetSeat(EntityUid motorbike) =>
        CompOrNull<MCVehicleSidecarMountComponent>(motorbike)?.Seat;

    // Match the default bias of four-direction RSI frames on both sides of prediction.
    internal static Direction GetBikeFacing(Angle rotation)
    {
        var angle = rotation.Reduced().FlipPositive().Theta;
        var quadrant = Math.Floor(angle / MathHelper.PiOver2);
        var bias = (quadrant % 2 - 0.5) * Robust.Shared.CVars.RenderSpriteDirectionBias.DefaultValue;
        return new Angle(angle + bias).GetCardinalDir();
    }

    private EntityCoordinates GetSeatCoordinates(Entity<MCVehicleSidecarMountComponent> bike)
    {
        var rotation = _transform.GetWorldRotation(bike);
        var correction = GetBikeFacing(rotation).ToAngle() - rotation;
        return new EntityCoordinates(bike, correction.RotateVec(bike.Comp.SeatOffset));
    }

    internal void AlignSeat(EntityUid seat, TransformComponent transform)
    {
        var parent = transform.ParentUid;
        if (!TryComp<MCVehicleSidecarMountComponent>(parent, out var mount) || mount.Seat != seat)
            return;

        var coordinates = GetSeatCoordinates((parent, mount));
        _transform.SetLocalPositionNoLerp(seat, coordinates.Position, transform);
    }

    /// <summary>
    /// Returns the passenger currently buckled into the installed sidecar, if any.
    /// </summary>
    public EntityUid? GetPassenger(EntityUid motorbike)
    {
        if (!TryComp<StrapComponent>(GetSeat(motorbike), out var strap))
            return null;

        foreach (var passenger in strap.BuckledEntities)
            return passenger;

        return null;
    }

    private void OnInteractUsing(Entity<MCVehicleSidecarMountComponent> bike, ref InteractUsingEvent args)
    {
        if (_net.IsClient || args.Handled)
            return;

        var attaching = IsSidecarPart(bike, args.Used);
        if (!attaching && !_tools.HasQuality(args.Used, WrenchQuality))
            return;

        args.Handled = true;
        if (!TryGetRefitSlot(bike, args.User, attaching, out _))
            return;

        var work = new DoAfterArgs(EntityManager, args.User, bike.Comp.RefitDelay,
            new MCVehicleSidecarDoAfterEvent(), bike, bike, args.Used)
        {
            NeedHand = true,
            BreakOnMove = true,
            BreakOnDamage = true,
            BlockDuplicate = true,
            CancelDuplicate = false,
        };
        if (_doAfter.TryStartDoAfter(work))
        {
            var message = attaching ? "mc-vehicle-sidecar-start-attach" : "mc-vehicle-sidecar-start-detach";
            _popup.PopupEntity(Loc.GetString(message), bike, args.User);
        }
    }

    private void OnRefitComplete(Entity<MCVehicleSidecarMountComponent> bike, ref MCVehicleSidecarDoAfterEvent args)
    {
        if (_net.IsClient || args.Cancelled || args.Handled || args.Used is not { } used ||
            !_hands.IsHolding(args.User, used))
            return;

        args.Handled = true;
        var attaching = IsSidecarPart(bike, used);
        if (!attaching && !_tools.HasQuality(used, WrenchQuality) ||
            !TryGetRefitSlot(bike, args.User, attaching, out var slot))
            return;

        if (attaching)
        {
            if (!_containers.Insert(used, slot))
                return;

            bike.Comp.Seat = SpawnAttachedTo(bike.Comp.SeatPrototype, GetSeatCoordinates(bike));
            Dirty(bike);
            _movement.RefreshMovementSpeedModifiers(bike);
        }
        else if (slot.ContainedEntity is not { } part || !_containers.Remove(part, slot))
        {
            return;
        }

        var message = attaching ? "mc-vehicle-sidecar-attached" : "mc-vehicle-sidecar-detached";
        _popup.PopupEntity(Loc.GetString(message), bike, args.User);
    }

    private bool TryGetRefitSlot(
        Entity<MCVehicleSidecarMountComponent> bike,
        EntityUid user,
        bool attaching,
        [NotNullWhen(true)] out ContainerSlot? slot)
    {
        slot = null;
        if (!_containers.TryGetContainer(bike, SidecarSlot, out var container) || container is not ContainerSlot sidecar)
            return false;

        if (TryComp<StrapComponent>(bike, out var strap) && strap.BuckledEntities.Count > 0 ||
            GetPassenger(bike) is not null)
        {
            _popup.PopupEntity(Loc.GetString("mc-vehicle-sidecar-occupied"), bike, user, PopupType.SmallCaution);
            return false;
        }

        var installed = sidecar.ContainedEntity is not null;
        if (attaching == installed)
        {
            var message = installed ? "mc-vehicle-sidecar-already-attached" : "mc-vehicle-sidecar-missing";
            _popup.PopupEntity(Loc.GetString(message), bike, user, PopupType.SmallCaution);
            return false;
        }

        slot = sidecar;
        return true;
    }

    private bool IsSidecarPart(Entity<MCVehicleSidecarMountComponent> bike, EntityUid item) =>
        MetaData(item).EntityPrototype?.ID == bike.Comp.Part.Id;

    private void OnPartRemoved(Entity<MCVehicleSidecarMountComponent> bike, ref EntRemovedFromContainerMessage args)
    {
        if (_net.IsClient || args.Container.ID != SidecarSlot)
            return;

        RemoveSeat(bike);
        if (TerminatingOrDeleted(bike))
            return;

        Dirty(bike);
        _movement.RefreshMovementSpeedModifiers(bike);
    }

    private void OnShutdown(Entity<MCVehicleSidecarMountComponent> bike, ref ComponentShutdown args)
    {
        if (_net.IsServer)
            RemoveSeat(bike);
    }

    private void RemoveSeat(Entity<MCVehicleSidecarMountComponent> bike)
    {
        if (bike.Comp.Seat is not { } seat)
            return;

        bike.Comp.Seat = null;
        if (TryComp<StrapComponent>(seat, out var strap) && !TerminatingOrDeleted(seat))
            _buckle.StrapSetEnabled(seat, false, strap);

        QueueDel(seat);
    }

    private void OnRefreshSpeed(
        Entity<MCVehicleSidecarMountComponent> bike,
        ref RefreshMovementSpeedModifiersEvent args)
    {
        if (bike.Comp.Seat is not null)
            args.ModifySpeed(bike.Comp.SpeedMultiplier, bike.Comp.SpeedMultiplier);
    }
}
