using System.Linq;
using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared._MC.Armor.Modules.Features.Vali.Components;
using Content.Shared._MC.Armor.Modules.Features.Vali.Events;
using Content.Shared._MC.Popup;
using Content.Shared._MC.Weapon.Vali.Components;
using Content.Shared._MC.Weapon.Vali.Events;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.DoAfter;
using Content.Shared.Hands;
using Content.Shared.Interaction.Components;

namespace Content.Shared._MC.Armor.Modules.Features.Vali;

public sealed partial class MCModuleValiSystem
{
    private void OnActionConnect(
        Entity<MCModuleValiComponent> entity,
        ref MCArmorModuleRelayedEvent<MCModuleValiConnectActionEvent> relayed)
    {
        var args = relayed.Args;
        if (!CanHandleAction(entity, args, ConnectAction))
            return;

        args.Handled = true;

        if (DisconnectWeapon(entity))
            return;

        if (_doAfter.IsRunning(entity.Comp.PendingConnection))
            return;

        var user = args.Performer;
        if (!_hands.TryGetActiveItem(user, out var weapon) || !HasComp<MCWeaponValiComponent>(weapon))
        {
            _popup.PopupLocEntServer(user, "mc-module-vali-hold-harvester");
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager,
            user,
            entity.Comp.ConnectTime,
            new MCValiConnectDoAfterEvent(),
            entity,
            user,
            weapon)
        {
            BreakOnDamage = true,
            BreakOnDropItem = true,
            BreakOnHandChange = true,
            CancelDuplicate = false,
        };

        _doAfter.TryStartDoAfter(doAfter, out entity.Comp.PendingConnection);
    }

    private void OnConnectFinished(Entity<MCModuleValiComponent> entity, ref MCValiConnectDoAfterEvent args)
    {
        if (_net.IsClient || entity.Comp.PendingConnection != args.DoAfter.Id)
            return;

        entity.Comp.PendingConnection = null;

        if (args.Handled
            || args.Cancelled
            || args.Used is not { } weapon
            || entity.Comp.Wearer != args.User
            || !_hands.IsHolding(args.User, weapon)
            || entity.Comp.ConnectedWeaponUid is not null
            || !HasComp<MCWeaponValiComponent>(weapon)
            || HasComp<MCValiWeaponLinkComponent>(weapon))
            return;

        args.Handled = true;

        var link = AddComp<MCValiWeaponLinkComponent>(weapon);
        link.Module = entity;
        link.AddedDropRestriction = !HasComp<UnremoveableComponent>(weapon);

        EnsureComp<UnremoveableComponent>(weapon);

        entity.Comp.ConnectedWeaponUid = weapon;
        SetActionToggled(entity.Comp, ConnectAction, true);
    }

    private void OnMeleeHit(
        Entity<MCValiWeaponLinkComponent> entity,
        ref MCWeaponValiMeleeHitEvent args)
    {
        var moduleUid = entity.Comp.Module;

        if (_net.IsClient
            || !TryComp<MCModuleValiComponent>(moduleUid, out var module)
            || module.ConnectedWeaponUid != entity.Owner
            || module.Wearer != args.User
            || !TryComp<MCWeaponValiComponent>(entity, out var vali))
            return;

        var harvested = args.HitEntities
            .Where(target => HasComp<XenoComponent>(target) && !_mobState.IsDead(target))
            .Sum(_ => vali.HarvestAmount);

        if (harvested > 0)
            SetResource((moduleUid, module), module.Resource + harvested);
    }

    private void OnLinkedWeaponDropped(Entity<MCValiWeaponLinkComponent> entity, ref GotUnequippedHandEvent args)
    {
        if (_net.IsClient)
            return;

        RemComp<MCValiWeaponLinkComponent>(entity);
    }

    private void OnWeaponLinkShutdown(Entity<MCValiWeaponLinkComponent> entity, ref ComponentShutdown args)
    {
        if (_net.IsClient)
            return;

        if (entity.Comp.AddedDropRestriction && !TerminatingOrDeleted(entity))
            RemComp<UnremoveableComponent>(entity);

        if (TryComp<MCModuleValiComponent>(entity.Comp.Module, out var module) && module.ConnectedWeaponUid == entity.Owner)
            ClearWeaponConnection((entity.Comp.Module, module));
    }

    private bool DisconnectWeapon(Entity<MCModuleValiComponent> entity)
    {
        if (entity.Comp.ConnectedWeaponUid is not { } weapon)
            return false;

        ClearWeaponConnection(entity);

        if (TryComp<MCValiWeaponLinkComponent>(weapon, out var link) && link.Module == entity.Owner)
            RemComp<MCValiWeaponLinkComponent>(weapon);

        return true;
    }

    private void ClearWeaponConnection(Entity<MCModuleValiComponent> entity)
    {
        entity.Comp.ConnectedWeaponUid = null;
        SetActionToggled(entity.Comp, ConnectAction, false);
    }
}
