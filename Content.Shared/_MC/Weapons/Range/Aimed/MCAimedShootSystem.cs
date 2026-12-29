using Content.Shared._RMC14.Attachable.Systems;
using Content.Shared._RMC14.Weapons.Ranged.IFF;
using Content.Shared.Actions;
using Content.Shared.Hands;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Movement.Systems;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;

namespace Content.Shared._MC.Weapons.Range.Aimed;

public sealed partial class MCAimedShootSystem : EntitySystem
{
    [Dependency] private readonly SharedActionsSystem _actions = null!;
    [Dependency] private readonly SharedGunSystem _gun = null!;
    [Dependency] private readonly GunIFFSystem _gunIff = null!;
    [Dependency] private readonly SharedHandsSystem _hands = null!;
    [Dependency] private readonly MovementSpeedModifierSystem _movementSpeed = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCAimedShootComponent, GetItemActionsEvent>(OnGetItemActions);
        SubscribeLocalEvent<MCAimedShootComponent, MCAimedShootActionEvent>(OnToggleAction);

        /*
        SubscribeLocalEvent<MCAimedShootComponent, AmmoShotEvent>(
            OnAmmoShotModifiers,
            after: new[] { typeof(GunIFFSystem), typeof(AttachableIFFSystem) }
        );
        */

        SubscribeLocalEvent<MCAimedShootComponent, GotEquippedHandEvent>(OnGotEquippedHand);
        SubscribeLocalEvent<MCAimedShootComponent, GotUnequippedHandEvent>(OnGotUnequippedHand);

        SubscribeLocalEvent<MCAimedShootComponent, GunRefreshModifiersEvent>(OnRefreshModifiers);
        SubscribeLocalEvent<MCAimedShootComponent, HeldRelayedEvent<RefreshMovementSpeedModifiersEvent>>(OnRefreshMovementSpeedModifiers);
    }

    /// <summary>
    /// Returns whether the entity holds a weapon with aimed fire enabled in any hand.
    /// </summary>
    public bool HasActiveAimedWeapon(Entity<HandsComponent?> holder)
    {
        foreach (var item in _hands.EnumerateHeld(holder))
        {
            if (TryComp<MCAimedShootComponent>(item, out var aimedShoot) && aimedShoot.Active)
                return true;
        }

        return false;
    }

    private void OnGetItemActions(Entity<MCAimedShootComponent> entity, ref GetItemActionsEvent args)
    {
        if (!args.InHands)
            return;

        var previousAction = entity.Comp.Action;
        args.AddAction(ref entity.Comp.Action, entity.Comp.ActionId);
        if (previousAction != entity.Comp.Action)
            DirtyField(entity, entity.Comp, nameof(MCAimedShootComponent.Action));

        _actions.SetToggled(entity.Comp.Action, entity.Comp.Active);
    }

    private void OnToggleAction(Entity<MCAimedShootComponent> entity, ref MCAimedShootActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        entity.Comp.Active = !entity.Comp.Active;
        DirtyField(entity, entity.Comp, nameof(MCAimedShootComponent.Active));
        _actions.SetToggled(args.Action.Owner, entity.Comp.Active);

        if (entity.Comp.IffFollowsAim)
        {
            EnsureComp<GunIFFComponent>(entity);
            _gunIff.SetIFFState(entity, entity.Comp.Active);
        }

        RefreshModifiers(entity, args.Performer);
    }

    private void OnGotEquippedHand(Entity<MCAimedShootComponent> entity, ref GotEquippedHandEvent args) =>
        RefreshModifiers(entity, args.User);

    private void OnGotUnequippedHand(Entity<MCAimedShootComponent> entity, ref GotUnequippedHandEvent args) =>
        RefreshModifiers(entity, args.User);
}
