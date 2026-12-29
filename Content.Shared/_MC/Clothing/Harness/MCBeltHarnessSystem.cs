using Content.Shared._MC.Clothing.Harness.Components;
using Content.Shared._MC.Clothing.Harness.Events;
using Content.Shared._RMC14.Armor.Magnetic;
using Content.Shared.Examine;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Item;
using Content.Shared.Popups;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;

namespace Content.Shared._MC.Clothing.Harness;

public sealed partial class MCBeltHarnessSystem : EntitySystem
{
    [Dependency] private INetManager _net = null!;
    [Dependency] private InventorySystem _inventory = null!;
    [Dependency] private SharedAppearanceSystem _appearance = null!;
    [Dependency] private SharedAudioSystem _audio = null!;
    [Dependency] private SharedContainerSystem _containers = null!;
    [Dependency] private SharedHandsSystem _hands = null!;
    [Dependency] private SharedPopupSystem _popup = null!;
    [Dependency] private ThrownItemSystem _thrownItems = null!;

    [SubscribeLocalEvent]
    private void OnExamine(Entity<MCBeltHarnessComponent> harness, ref ExaminedEvent args)
    {
        if (harness.Comp.Item is { } item)
            args.PushMarkup(Loc.GetString("mc-belt-harness-examine", ("item", item)));
    }

    [SubscribeLocalEvent]
    private void OnEquipped(Entity<MCBeltHarnessComponent> harness, ref GotEquippedEvent args)
    {
        if (_net.IsClient || (args.SlotFlags & SlotFlags.BELT) == 0)
            return;

        _popup.PopupEntity(Loc.GetString("mc-belt-harness-instructions"), harness, args.Equipee);
    }

    [SubscribeLocalEvent]
    private void OnUnequipped(Entity<MCBeltHarnessComponent> harness, ref GotUnequippedEvent args)
    {
        if (_net.IsClient || (args.SlotFlags & SlotFlags.BELT) == 0)
            return;

        Unclip(harness, args.Equipee);
    }

    [SubscribeLocalEvent]
    private void OnHarnessShutdown(Entity<MCBeltHarnessComponent> harness, ref ComponentShutdown args)
    {
        if (_net.IsClient)
            return;

        Unclip(harness);
    }

    [SubscribeLocalEvent]
    private void OnItemShutdown(Entity<MCBeltHarnessItemComponent> item, ref ComponentShutdown args)
    {
        if (_net.IsClient ||
            !TryComp<MCBeltHarnessComponent>(item.Comp.Harness, out var harness) || harness.Item != item.Owner)
            return;

        SetClippedItem((item.Comp.Harness, harness), null);
    }

    [SubscribeLocalEvent]
    private void OnThrown(Entity<MCBeltHarnessItemComponent> item, ref ThrownEvent args)
    {
        if (_net.IsClient || args.User is not { } wearer)
            return;

        QueueCatch(item, wearer);
    }

    [SubscribeLocalEvent]
    private void OnItemLeavesHand(Entity<MCBeltHarnessItemComponent> item, ref GotUnequippedHandEvent args)
    {
        if (_net.IsClient)
            return;

        QueueCatch(item, args.User);
    }

    [SubscribeLocalEvent]
    private void OnItemLeavesSlot(Entity<MCBeltHarnessItemComponent> item, ref GotUnequippedEvent args)
    {
        if (_net.IsClient)
            return;

        QueueCatch(item, args.Equipee);
    }

    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<MCBeltHarnessComponent> harness, ref InteractUsingEvent args)
    {
        if (args.Handled ||
            !HasComp<HumanoidAppearanceComponent>(args.User) ||
            !HasComp<ItemComponent>(args.Used) ||
            HasComp<VirtualItemComponent>(args.Used) ||
            !_hands.IsHolding(args.User, args.Used))
            return;

        args.Handled = true;

        if (_net.IsClient)
            return;

        var user = args.User;
        var item = args.Used;
        if (!IsWornBy(harness, user))
        {
            _popup.PopupEntity(Loc.GetString("mc-belt-harness-must-wear"), harness, user);
            return;
        }

        if (harness.Comp.Item == item)
        {
            Unclip(harness, user);
            return;
        }

        if (harness.Comp.Item is { } clipped)
        {
            _popup.PopupEntity(Loc.GetString("mc-belt-harness-occupied", ("item", clipped)), harness, user);
            return;
        }

        if (HasComp<MCBeltHarnessItemComponent>(item))
        {
            _popup.PopupEntity(Loc.GetString("mc-belt-harness-already-clipped"), harness, user);
            return;
        }

        var link = AddComp<MCBeltHarnessItemComponent>(item);
        link.Harness = harness;
        Dirty(item, link);

        SetClippedItem(harness, item);

        _audio.PlayPvs(harness.Comp.ClipSound, harness);
        _popup.PopupEntity(Loc.GetString("mc-belt-harness-clipped", ("item", item)), harness, user);
    }

    private bool IsWornBy(EntityUid harness, EntityUid user) =>
        _inventory.TryGetSlotEntity(user, "belt", out var belt) && belt == harness;

    private void QueueCatch(Entity<MCBeltHarnessItemComponent> item, EntityUid wearer)
    {
        if (!IsWornBy(item.Comp.Harness, wearer))
            return;

        QueueLocalEvent(new MCBeltHarnessCatchEvent(item, wearer));
    }

    [SubscribeLocalEvent]
    private void OnCatch(MCBeltHarnessCatchEvent args)
    {
        if (_net.IsClient)
            return;

        var item = args.Item;
        var wearer = args.Wearer;
        var harnessUid = item.Comp.Harness;
        if (item.Comp.Deleted ||
            TerminatingOrDeleted(item) ||
            TerminatingOrDeleted(harnessUid) ||
            TerminatingOrDeleted(wearer) ||
            !IsWornBy(harnessUid, wearer) ||
            !TryComp<MCBeltHarnessComponent>(harnessUid, out var belt) ||
            belt.Item != item.Owner)
            return;

        var harness = new Entity<MCBeltHarnessComponent>(harnessUid, belt);
        if (_containers.TryGetContainingContainer(item.Owner, out var container))
        {
            if (container.Owner != wearer)
                Unclip(harness, wearer);

            return;
        }

        foreach (var slot in harness.Comp.CatchSlots)
        {
            var magneticArmorCatch = slot == "suitstorage" &&
                                     HasComp<GunComponent>(item) &&
                                     _inventory.TryGetSlotEntity(wearer, "outerClothing", out var armor) &&
                                     HasComp<RMCMagneticArmorComponent>(armor);
            if (!_inventory.TryEquip(wearer, item, slot, silent: true, force: magneticArmorCatch))
                continue;

            if (TryComp<ThrownItemComponent>(item, out var thrown))
                _thrownItems.StopThrow(item, thrown);

            _popup.PopupEntity(Loc.GetString("mc-belt-harness-caught", ("item", item.Owner)), harness, wearer);
            return;
        }

        Unclip(harness, wearer);
    }

    private void SetClippedItem(Entity<MCBeltHarnessComponent> harness, EntityUid? item)
    {
        harness.Comp.Item = item;

        if (TerminatingOrDeleted(harness) || harness.Comp.Deleted)
            return;

        Dirty(harness);

        _appearance.SetData(harness, MCBeltHarnessVisuals.Clipped, item is not null);
    }

    private void Unclip(Entity<MCBeltHarnessComponent> harness, EntityUid? user = null)
    {
        if (harness.Comp.Item is not { } item)
            return;

        SetClippedItem(harness, null);

        if (TryComp<MCBeltHarnessItemComponent>(item, out var link) && link.Harness == harness.Owner)
            RemComp(item, link);

        if (user is not { } wearer || TerminatingOrDeleted(wearer) || TerminatingOrDeleted(harness) ||
            TerminatingOrDeleted(item))
            return;

        _audio.PlayPvs(harness.Comp.ClipSound, harness);
        _popup.PopupEntity(Loc.GetString("mc-belt-harness-unclipped", ("item", item)), harness, wearer);
    }
}
