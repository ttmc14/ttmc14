using Content.Server._MC.MarkerEye;
using Content.Shared._MC.MarkerEye.Events;
using Content.Shared._MC.Vehicle.Unmanned.Events;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Robust.Server.GameObjects;
using Robust.Shared.Analyzers;

namespace Content.Server._MC.Vehicle.Unmanned;

/// <summary>
/// Pairs handheld remotes with vehicles and starts or stops control through MarkerEye.
/// </summary>
public sealed partial class MCUnmannedControlSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = null!;
    [Dependency] private SharedPointLightSystem _lights = null!;
    [Dependency] private MCMarkerEyeControlSystem _markerEye = null!;
    [Dependency] private SharedPopupSystem _popup = null!;

    [SubscribeLocalEvent]
    private void OnLink(Entity<MCUnmannedVehicleComponent> vehicle, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<MCUnmannedRemoteComponent>(args.Used, out var remote) ||
            !_hands.IsHolding(args.User, args.Used))
            return;

        args.Handled = true;
        if (remote.Vehicle == vehicle.Owner)
        {
            Unlink((args.Used, remote));
            _popup.PopupEntity(Loc.GetString("mc-unmanned-unlinked"), vehicle, args.User);
            return;
        }

        if (vehicle.Comp.Controller is not null || !_markerEye.IsAvailable(vehicle))
        {
            _popup.PopupEntity(Loc.GetString("mc-unmanned-busy"), vehicle, args.User);
            return;
        }

        Unlink((args.Used, remote));
        remote.Vehicle = vehicle;
        vehicle.Comp.Controller = args.Used;
        _popup.PopupEntity(Loc.GetString("mc-unmanned-linked", ("vehicle", vehicle.Owner)), vehicle, args.User);
    }

    private void Unlink(Entity<MCUnmannedRemoteComponent> remote)
    {
        var target = remote.Comp.Vehicle;
        remote.Comp.Vehicle = null;
        if (target is not { } uid || !TryComp<MCUnmannedVehicleComponent>(uid, out var vehicle) ||
            vehicle.Controller != remote.Owner)
            return;

        vehicle.Controller = null;
        _markerEye.StopControl(uid);
    }

    [SubscribeLocalEvent]
    private void OnUse(Entity<MCUnmannedRemoteComponent> remote, ref UseInHandEvent args)
    {
        if (args.Handled || !_hands.IsHolding(args.User, remote.Owner))
            return;

        args.Handled = true;
        if (remote.Comp.Vehicle is not { } uid || !TryComp<MCUnmannedVehicleComponent>(uid, out var vehicle) ||
            vehicle.Controller != remote.Owner)
        {
            _popup.PopupEntity(Loc.GetString("mc-unmanned-unpaired"), remote, args.User);
            return;
        }

        if (!_markerEye.TryStartControl(args.User, uid))
            _popup.PopupEntity(Loc.GetString("mc-unmanned-busy"), remote, args.User);
    }

    [SubscribeLocalEvent]
    private void OnLeave(Entity<MCUnmannedVehicleComponent> vehicle, ref MCUnmannedLeaveEvent args)
    {
        if (args.Handled || args.Performer != vehicle.Owner)
            return;

        args.Handled = true;
        _markerEye.StopControl(vehicle.Owner);
    }

    [SubscribeLocalEvent]
    private void OnControlChanged(Entity<MCUnmannedVehicleComponent> vehicle, ref MCMarkerEyeControlChangedEvent args)
    {
        if (HasComp<PointLightComponent>(vehicle))
            _lights.SetEnabled(vehicle, args.Active);
    }

    [SubscribeLocalEvent]
    private void OnDropped(Entity<MCUnmannedRemoteComponent> remote, ref GotUnequippedHandEvent args) =>
        _markerEye.StopControl(remote.Comp.Vehicle);

    [SubscribeLocalEvent]
    private void OnRemoteShutdown(Entity<MCUnmannedRemoteComponent> remote, ref ComponentShutdown args) =>
        Unlink(remote);

    [SubscribeLocalEvent]
    private void OnVehicleShutdown(Entity<MCUnmannedVehicleComponent> vehicle, ref ComponentShutdown args)
    {
        _markerEye.StopControl(vehicle.Owner);
        if (TryComp<MCUnmannedRemoteComponent>(vehicle.Comp.Controller, out var remote) &&
            remote.Vehicle == vehicle.Owner)
        {
            remote.Vehicle = null;
        }
    }
}
