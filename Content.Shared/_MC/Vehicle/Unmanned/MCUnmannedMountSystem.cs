using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Shared._MC.Vehicle.Unmanned.Components;
using Content.Shared._MC.Vehicle.Unmanned.Events;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Tools.Systems;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;

namespace Content.Shared._MC.Vehicle.Unmanned;

/// <summary>
/// Services independent vehicle mounts and keeps their installed items in engine containers.
/// </summary>
public sealed partial class MCUnmannedMountSystem : EntitySystem
{
    [Dependency] private INetManager _net = null!;
    [Dependency] private SharedContainerSystem _containers = null!;
    [Dependency] private SharedDoAfterSystem _doAfter = null!;
    [Dependency] private SharedHandsSystem _hands = null!;
    [Dependency] private ItemSlotsSystem _itemSlots = null!;
    [Dependency] private SharedPopupSystem _popup = null!;
    [Dependency] private SharedToolSystem _tools = null!;

    /// <summary>
    /// Finds the vehicle and mount that currently hold the module.
    /// </summary>
    public bool TryGetMount(EntityUid module, out EntityUid vehicle, [NotNullWhen(true)] out MCUnmannedMountSlot? slot)
    {
        vehicle = default;
        slot = null;
        if (!_containers.TryGetContainingContainer(module, out var container) ||
            container is not ContainerSlot { ContainedEntity: { } installed } || installed != module ||
            !TryComp<MCUnmannedMountComponent>(container.Owner, out var mount) ||
            !mount.Slots.TryGetValue(container.ID, out slot) || !Fits(slot, module))
            return false;

        vehicle = container.Owner;
        return true;
    }

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<MCUnmannedMountComponent> vehicle, ref MapInitEvent args)
    {
        if (_net.IsClient)
            return;

        foreach (var (id, config) in vehicle.Comp.Slots)
        {
            var slot = _containers.EnsureContainer<ContainerSlot>(vehicle, id);
            if (slot.ContainedEntity is { } installed)
            {
                if (Fits(config, installed))
                    InstallEffects(vehicle, id, config, installed);

                continue;
            }

            if (config.StartingModule is not { } prototype)
                continue;

            var module = Spawn(prototype, Transform(vehicle).Coordinates);
            if (!Fits(config, module) || !_containers.Insert(module, slot))
                QueueDel(module);
        }

        RefreshWeapon(vehicle);
    }

    [SubscribeLocalEvent]
    private void OnInsertAttempt(Entity<MCUnmannedMountComponent> vehicle, ref ContainerIsInsertingAttemptEvent args)
    {
        if (vehicle.Comp.Slots.TryGetValue(args.Container.ID, out var config) && !Fits(config, args.EntityUid))
            args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnInteract(Entity<MCUnmannedMountComponent> vehicle, ref InteractUsingEvent args)
    {
        if (_net.IsClient || args.Handled)
            return;

        var item = args.Used;
        foreach (var (id, config) in vehicle.Comp.Slots)
        {
            if (!TryGetSlot(vehicle, id, out var slot))
                continue;

            if (CanService(config, slot, item))
            {
                args.Handled = true;
                StartService(vehicle, id, args.User, item);
                return;
            }

            if (slot.ContainedEntity is not { } gun || !TryGetMagazineSlot(gun, out var magazine) ||
                !magazine.InsertOnInteract || !_itemSlots.CanInsert(gun, item, args.User, magazine, magazine.Swap))
                continue;

            var reload = new InteractUsingEvent(args.User, item, gun, args.ClickLocation);
            RaiseLocalEvent(gun, reload);
            if (!reload.Handled)
                continue;

            args.Handled = true;
            return;
        }

        if (!HasComp<MCUnmannedModuleComponent>(item) &&
            !vehicle.Comp.Slots.Values.Any(config => HasRemovalTool(config, item)))
            return;

        args.Handled = true;
        _popup.PopupEntity(Loc.GetString("mc-unmanned-incompatible"), vehicle, args.User);
    }

    [SubscribeLocalEvent]
    private void OnServiceVerbs(Entity<MCUnmannedMountComponent> vehicle, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (_net.IsClient || !args.CanAccess || !args.CanInteract || args.Using is not { } item)
            return;

        if (vehicle.Comp.Slots.Count < 2)
            return;

        var user = args.User;
        foreach (var (id, config) in vehicle.Comp.Slots)
        {
            if (!TryGetSlot(vehicle, id, out var slot) || !CanService(config, slot, item))
                continue;

            args.Verbs.Add(new InteractionVerb
            {
                Text = Loc.GetString("mc-unmanned-service-slot", ("slot", GetName(id, config))),
                Act = () => StartService(vehicle, id, user, item),
            });
        }
    }

    [SubscribeLocalEvent]
    private void OnMagazineVerbs(Entity<MCUnmannedMountComponent> vehicle, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (_net.IsClient || !args.CanAccess || !args.CanInteract || args.Hands is null)
            return;

        var user = args.User;
        foreach (var id in vehicle.Comp.Slots.Keys)
        {
            if (!TryGetSlot(vehicle, id, out var slot) || slot.ContainedEntity is not { } gun ||
                !TryGetMagazineSlot(gun, out var magazine) || magazine.Item is not { } item ||
                !_itemSlots.CanEject(gun, user, magazine))
                continue;

            args.Verbs.Add(new AlternativeVerb
            {
                Text = Name(item),
                Category = VerbCategory.Eject,
                IconEntity = GetNetEntity(item),
                Act = () => _itemSlots.TryEjectToHands(gun, magazine, user),
            });
        }
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<MCUnmannedMountComponent> vehicle, ref ExaminedEvent args)
    {
        foreach (var (id, config) in vehicle.Comp.Slots)
        {
            if (!TryGetSlot(vehicle, id, out var slot) || slot.ContainedEntity is not { } item)
                continue;

            args.PushMarkup(Loc.GetString("mc-unmanned-installed-slot", ("slot", GetName(id, config)), ("item", item)));
            if (!HasComp<MagazineAmmoProviderComponent>(item))
                continue;

            var ammo = new GetAmmoCountEvent();
            RaiseLocalEvent(item, ref ammo);

            args.PushMarkup(Loc.GetString("mc-unmanned-rounds", ("count", ammo.Count)));
        }
    }

    [SubscribeLocalEvent]
    private void OnService(Entity<MCUnmannedMountComponent> vehicle, ref MCUnmannedServiceEvent args)
    {
        if (_net.IsClient || args.Cancelled || args.Handled ||args.Used is not { } item ||
            !_hands.IsHolding(args.User, item) ||
            !vehicle.Comp.Slots.TryGetValue(args.Slot, out var config) ||
            !TryGetSlot(vehicle, args.Slot, out var slot) ||
            GetNetEntity(slot.ContainedEntity) != args.Payload ||
            !CanService(config, slot, item))
            return;

        args.Handled = true;

        if (slot.ContainedEntity is not { } installed)
        {
            _hands.TryDropIntoContainer(args.User, item, slot);
            return;
        }

        if (_containers.Remove(installed, slot))
            _hands.TryPickupAnyHand(args.User, installed);
    }

    private bool TryGetMagazineSlot(EntityUid gun, [NotNullWhen(true)] out ItemSlot? magazine)
    {
        magazine = null;
        return TryComp<ItemSlotsComponent>(gun, out var slots) &&
            _itemSlots.TryGetSlot(gun, SharedGunSystem.MagazineSlot, out magazine, slots);
    }

    private void StartService(Entity<MCUnmannedMountComponent> vehicle, string id, EntityUid user, EntityUid item)
    {
        if (!vehicle.Comp.Slots.TryGetValue(id, out var config) ||
            !TryGetSlot(vehicle, id, out var slot) ||
            !CanService(config, slot, item) ||
            !_hands.IsHolding(user, item))
            return;

        var ev = new MCUnmannedServiceEvent { Slot = id, Payload = GetNetEntity(slot.ContainedEntity) };
        var work = new DoAfterArgs(EntityManager, user, config.ServiceDelay, ev, vehicle, vehicle, item)
        {
            NeedHand = true,
            BreakOnMove = true,
            BreakOnDamage = true,
            DistanceThreshold = config.ServiceDistance,
            BlockDuplicate = true,
            CancelDuplicate = false,
        };
        _doAfter.TryStartDoAfter(work);
    }

    private bool CanService(MCUnmannedMountSlot config, ContainerSlot slot, EntityUid item) =>
        slot.ContainedEntity is null
            ? Fits(config, item) && _containers.CanInsert(item, slot)
            : HasRemovalTool(config, item);

    private bool HasRemovalTool(MCUnmannedMountSlot config, EntityUid item) =>
        config.RemovalTool is { } quality && _tools.HasQuality(item, quality);

    private bool Fits(MCUnmannedMountSlot config, EntityUid item) =>
        TryComp<MCUnmannedModuleComponent>(item, out var module) && config.Interfaces.Contains(module.Interface);

    private bool TryGetSlot(EntityUid vehicle, string id, [NotNullWhen(true)] out ContainerSlot? slot)
    {
        _containers.TryGetContainer(vehicle, id, out var container);

        slot = container as ContainerSlot;
        return slot is not null;
    }

    private string GetName(string id, MCUnmannedMountSlot config) =>
        config.Name is { } name ? Loc.GetString(name) : id;
}
