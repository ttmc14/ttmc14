using System.Linq;
using Content.Shared._MC.Vehicle.Unmanned.Components;
using Content.Shared._MC.Vehicle.Unmanned.Events;
using Content.Shared._RMC14.Emplacements;
using Content.Shared.Actions;
using Content.Shared.Hands;
using Content.Shared.Movement.Systems;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Containers;

namespace Content.Shared._MC.Vehicle.Unmanned;

public sealed partial class MCUnmannedMountSystem
{
    [Dependency] private SharedActionsSystem _actions = null!;
    [Dependency] private RMCSharedWeaponControllerSystem _weapons = null!;
    [Dependency] private MetaDataSystem _metaData = null!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = null!;

    /// <summary>
    /// Returns the fitted module's overlay for the requested mount, when present.
    /// </summary>
    public MCUnmannedMountOverlay? GetOverlay(Entity<MCUnmannedMountComponent> vehicle, string id) =>
        vehicle.Comp.Overlays.TryGetValue(id, out var overlay) ? overlay : null;

    [SubscribeLocalEvent]
    private void OnInserted(Entity<MCUnmannedMountComponent> vehicle, ref EntInsertedIntoContainerMessage args)
    {
        if (_net.IsClient || !vehicle.Comp.Slots.TryGetValue(args.Container.ID, out var config) ||
            !Fits(config, args.Entity))
            return;

        InstallEffects(vehicle, args.Container.ID, config, args.Entity);
        RefreshWeapon(vehicle);
    }

    private void InstallEffects(Entity<MCUnmannedMountComponent> vehicle, string id, MCUnmannedMountSlot config,
        EntityUid item)
    {
        var module = Comp<MCUnmannedModuleComponent>(item);
        if (config.Layer is not null && module.Overlay is { } overlay)
        {
            vehicle.Comp.Overlays[id] = new MCUnmannedMountOverlay(overlay, module.OverlayColor);
            Dirty(vehicle);
        }

        if (vehicle.Comp.GrantedActions.ContainsKey(item))
            return;

        List<EntityUid> granted = new();
        foreach (var prototype in module.Actions)
        {
            if (_actions.AddAction(vehicle, prototype, container: item) is { } action)
                granted.Add(action);
        }

        if (config.FireControl && config.SelectWeaponAction is { } selector &&
            HasComp<GunComponent>(item) &&
            _actions.AddAction(vehicle, selector, container: item) is { } selectionAction)
        {
            _metaData.SetEntityName(selectionAction, Loc.GetString("mc-unmanned-select-weapon", ("weapon", Name(item))));
            granted.Add(selectionAction);
        }

        vehicle.Comp.GrantedActions.Add(item, granted);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<MCUnmannedMountComponent> vehicle, ref EntRemovedFromContainerMessage args)
    {
        if (_net.IsClient || !vehicle.Comp.Slots.ContainsKey(args.Container.ID) || TerminatingOrDeleted(vehicle))
            return;

        if (vehicle.Comp.Overlays.Remove(args.Container.ID))
            Dirty(vehicle);

        RemoveModuleActions(vehicle, args.Entity);
        RefreshWeapon(vehicle, removed: args.Entity);
    }

    [SubscribeLocalEvent]
    private void OnMountShutdown(Entity<MCUnmannedMountComponent> vehicle, ref ComponentShutdown args)
    {
        if (_net.IsClient || TerminatingOrDeleted(vehicle))
            return;

        foreach (var item in vehicle.Comp.GrantedActions.Keys.ToArray())
            RemoveModuleActions(vehicle, item);

        SetWeapon(vehicle, null);
    }

    private void RemoveModuleActions(Entity<MCUnmannedMountComponent> vehicle, EntityUid module)
    {
        if (!vehicle.Comp.GrantedActions.Remove(module, out var granted))
            return;

        foreach (var action in granted)
        {
            _actions.RemoveAction(vehicle.Owner, action);
            QueueDel(action);
        }
    }

    private void RefreshWeapon(Entity<MCUnmannedMountComponent> vehicle, EntityUid? removed = null)
    {
        if (vehicle.Comp.SelectedWeapon is { } selected && selected != removed &&
            TryGetMount(selected, out var owner, out var slot) && owner == vehicle.Owner && slot.FireControl)
            return;

        foreach (var (id, config) in vehicle.Comp.Slots)
        {
            if (!config.FireControl || !TryGetSlot(vehicle, id, out var candidate) ||
                candidate.ContainedEntity is not { } gun || gun == removed ||
                !Fits(config, gun) || !HasComp<GunComponent>(gun))
                continue;

            SetWeapon(vehicle, gun);
            return;
        }

        SetWeapon(vehicle, null);
    }

    private void SetWeapon(Entity<MCUnmannedMountComponent> vehicle, EntityUid? gun)
    {
        if (vehicle.Comp.SelectedWeapon == gun)
            return;

        if (gun is { } weapon)
            _weapons.StartControllingWeapon(vehicle, weapon);
        else if (!_weapons.TryGetControlledWeapon(vehicle, out var current, out _) ||
            current == vehicle.Comp.SelectedWeapon)
        {
            RemComp<WeaponControllerComponent>(vehicle);
        }

        vehicle.Comp.SelectedWeapon = gun;
        _movementSpeed.RefreshMovementSpeedModifiers(vehicle);
    }

    [SubscribeLocalEvent]
    private void OnRefreshMovement(Entity<MCUnmannedMountComponent> vehicle, ref RefreshMovementSpeedModifiersEvent args)
    {
        foreach (var module in vehicle.Comp.GrantedActions.Keys)
        {
            var moduleEvent = new MCUnmannedModuleRefreshMovementEvent(vehicle, args);
            RaiseLocalEvent(module, ref moduleEvent);
        }

        if (!_weapons.TryGetControlledWeapon(vehicle, out var weapon, out _))
            return;

        var ev = new HeldRelayedEvent<RefreshMovementSpeedModifiersEvent>(args);
        RaiseLocalEvent(weapon.Value, ref ev);
        args = ev.Args;
    }

    [SubscribeLocalEvent]
    private void OnSelectWeapon(Entity<MCUnmannedModuleComponent> gun, ref MCUnmannedSelectWeaponEvent args)
    {
        if (_net.IsClient || args.Handled || !TryGetMount(gun, out var vehicle, out var slot) ||
            !slot.FireControl || vehicle != args.Performer || !HasComp<GunComponent>(gun) ||
            !TryComp<MCUnmannedMountComponent>(vehicle, out var mount))
            return;

        args.Handled = true;
        SetWeapon((vehicle, mount), gun);
    }
}
