using System.Linq;
using Content.Shared._MC.Armor.Modules.Core.Components;
using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared.Actions;
using Content.Shared.Inventory;
using Robust.Shared.Containers;

namespace Content.Shared._MC.Armor.Modules.Core;

public abstract partial class MCArmorModuleSharedSystem
{
    private void InitializeContainer()
    {
        SubscribeLocalEvent<MCArmorModularClothingComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<MCArmorModularClothingComponent, EntRemovedFromContainerMessage>(OnRemoved);
    }

    private void OnInserted(Entity<MCArmorModularClothingComponent> entity, ref EntInsertedIntoContainerMessage args)
    {
        if (entity.Comp.ContainerId != args.Container.ID)
            return;

        var moduleUid = args.Entity;
        var slot = entity.Comp.Slots.FirstOrDefault(slot => slot.Module == moduleUid)
            ?? FindFreeSlotForModule(entity, moduleUid);
        if (slot == null || !ArmorModuleQuery.TryComp(moduleUid, out var module))
        {
            _container.Remove(moduleUid, args.Container, force: true);
            return;
        }

        slot.Module = moduleUid;
        RefreshModuleAppearance(entity);
        UpdateModule(entity, (moduleUid, module), inserted: true);
    }

    private void OnRemoved(Entity<MCArmorModularClothingComponent> entity, ref EntRemovedFromContainerMessage args)
    {
        if (entity.Comp.ContainerId != args.Container.ID)
            return;

        var moduleUid = args.Entity;

        var slot = entity.Comp.Slots.FirstOrDefault(slot => slot.Module == moduleUid);
        if (slot == null)
            return;

        slot.Module = null;
        RefreshModuleAppearance(entity);

        if (_net.IsClient || TerminatingOrDeleted(entity))
            return;

        if (entity.Comp.ModuleActions.Remove(moduleUid, out var actions) && entity.Comp.CurrentUser is { } user)
        {
            foreach (var action in actions)
                RemoveGrantedAction(user, action);
        }

        if (ArmorModuleQuery.TryComp(moduleUid, out var module))
            UpdateModule(entity, (moduleUid, module), inserted: false);
    }

    private void UpdateModule(
        Entity<MCArmorModularClothingComponent> armor,
        Entity<MCArmorModuleComponent> module,
        bool inserted)
    {
        if (_net.IsClient || TerminatingOrDeleted(armor))
            return;

        if (armor.Comp.CurrentUser is not { } user || !_inventory.TryGetContainingSlot(armor.Owner, out var slot))
        {
            ChangeModuleEffects(armor, module, null, inserted);
            return;
        }

        var oldArmorActions = module.Comp.Components.Count > 0
            ? CollectArmorActions(armor, user, slot.SlotFlags)
            : null;

        ChangeModuleEffects(armor, module, user, inserted);

        if (oldArmorActions != null)
        {
            // Components installed on the armor can provide their own equipment actions.
            var newArmorActions = CollectArmorActions(armor, user, slot.SlotFlags);
            foreach (var action in oldArmorActions.Except(newArmorActions))
            {
                RemoveGrantedAction(user, action);
            }

            newArmorActions.ExceptWith(oldArmorActions);
            if (newArmorActions.Count > 0)
            {
                _actions.GrantActions(user, newArmorActions, armor.Owner);
            }
        }

        if (inserted)
        {
            GrantModuleActions(armor, module, user, slot.SlotFlags);
        }
    }

    private void ChangeModuleEffects(
        Entity<MCArmorModularClothingComponent> armor,
        Entity<MCArmorModuleComponent> module,
        EntityUid? wearer,
        bool inserted)
    {
        if (inserted)
        {
            ApplyModuleEffects(armor, module, wearer);

            if (StorageQuery.HasComp(module) && StorageQuery.HasComp(armor))
                _storage.TransferEntities(module, armor);

            return;
        }

        if (!TerminatingOrDeleted(module) && StorageQuery.HasComp(module) && StorageQuery.HasComp(armor))
            _storage.TransferEntities(armor, module);

        RemoveModuleEffects(armor, module, wearer);
    }

    private void RefreshModuleAppearance(Entity<MCArmorModularClothingComponent> armor)
    {
        Dirty(armor);
        _item.VisualsChanged(armor);
    }

    private void RemoveGrantedAction(EntityUid wearer, EntityUid actionUid)
    {
        if (_actions.GetAction(actionUid) is { } action && action.Comp.AttachedEntity == wearer)
            _actions.RemoveAction(wearer, (action.Owner, action.Comp));
    }

    private SortedSet<EntityUid> CollectArmorActions(EntityUid armor, EntityUid wearer, SlotFlags flags)
    {
        var ev = new GetItemActionsEvent(_actionContainer, wearer, armor, flags);
        RaiseLocalEvent(armor, ev);
        return ev.Actions;
    }

    private void GrantModuleActions(
        Entity<MCArmorModularClothingComponent> armor,
        EntityUid module,
        EntityUid wearer,
        SlotFlags flags)
    {
        var ev = new GetItemActionsEvent(_actionContainer, wearer, armor, flags);
        RaiseLocalEvent(module, new MCArmorModuleRelayedEvent<GetItemActionsEvent>(ev));

        if (ev.Actions.Count == 0)
            return;

        armor.Comp.ModuleActions[module] = ev.Actions;

        _actions.GrantActions(wearer, ev.Actions, armor.Owner);
    }
}
