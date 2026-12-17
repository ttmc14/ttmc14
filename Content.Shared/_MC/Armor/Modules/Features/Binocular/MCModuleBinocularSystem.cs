using System.Numerics;
using Content.Shared._MC.Armor.Modules.Core.Components;
using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared._MC.Armor.Modules.Core;
using Content.Shared._MC.Armor.Modules.Features.Binocular.Components;
using Content.Shared._MC.Armor.Modules.Features.Binocular.Events;
using Content.Shared._RMC14.Actions;
using Content.Shared._RMC14.Weapons.Ranged;
using Content.Shared.Actions;
using Content.Shared.Camera;
using Content.Shared.Movement.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;

namespace Content.Shared._MC.Armor.Modules.Features.Binocular;

public sealed class MCModuleBinocularSystem : EntitySystem
{
    [Dependency] private readonly SharedActionsSystem _actions = null!;
    [Dependency] private readonly SharedContentEyeSystem _contentEye = null!;
    [Dependency] private readonly SharedRMCActionsSystem _rmcActions = null!;
    [Dependency] private readonly MCArmorModuleRelaySystem _mcArmorModuleRelay = null!;
    [Dependency] private readonly MCArmorModuleSharedSystem _armor = null!;
    [Dependency] private readonly INetManager _net = null!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCArmorModularClothingComponent, MCModuleBinocularActionEvent>(_mcArmorModuleRelay.RelayEvent);

        SubscribeLocalEvent<MCModuleBinocularComponent, MCArmorModuleRelayedEvent<GetItemActionsEvent>>(OnGetAction);
        SubscribeLocalEvent<MCModuleBinocularComponent, MCArmorModuleRelayedEvent<MCModuleBinocularActionEvent>>(OnAction);
        SubscribeLocalEvent<MCModuleBinocularComponent, MCArmorModuleUserChangedEvent>(OnUserChanged);
        SubscribeLocalEvent<MCModuleBinocularComponent, EntGotRemovedFromContainerMessage>(OnContainerRemoved);

        SubscribeLocalEvent<MCModuleBinocularActiveComponent, MapInitEvent>(OnActiveInit);
        SubscribeLocalEvent<MCModuleBinocularActiveComponent, ComponentRemove>(OnActiveRemove);
        SubscribeLocalEvent<MCModuleBinocularActiveComponent, MoveEvent>(OnActiveMove);
        SubscribeLocalEvent<MCModuleBinocularActiveComponent, GetEyeOffsetEvent>(OnActiveGetEyeOffset);
        SubscribeLocalEvent<MCModuleBinocularActiveComponent, BeforeAttemptShootEvent>(OnActiveShoot);
    }

    private void OnGetAction(Entity<MCModuleBinocularComponent> entity, ref MCArmorModuleRelayedEvent<GetItemActionsEvent> args)
    {
        if (_net.IsClient)
            return;

        _mcArmorModuleRelay.AddModuleAction(args.Args, ref entity.Comp.ActionUid, entity.Comp.ActionId);
        Dirty(entity);
    }

    private void OnAction(Entity<MCModuleBinocularComponent> entity, ref MCArmorModuleRelayedEvent<MCModuleBinocularActionEvent> relayedArgs)
    {
        var args = relayedArgs.Args;
        if (_net.IsClient || args.Handled || entity.Comp.ActionUid != args.Action.Owner ||
            _armor.GetUser(entity) != args.Performer)
            return;

        args.Handled = true;
        var user = args.Performer;

        if (RemCompDeferred<MCModuleBinocularActiveComponent>(user))
            return;

        var agilityComponent = new MCModuleBinocularActiveComponent
        {
            Module = entity,
            Zoom = entity.Comp.Zoom,
            Offset = Transform(user).LocalRotation.GetCardinalDir().ToVec() * entity.Comp.OffsetLength,
            CanMove = entity.Comp.CanMove,
        };

        AddComp(user, agilityComponent);
        Dirty(user, agilityComponent);
    }

    private void OnUserChanged(
        Entity<MCModuleBinocularComponent> entity,
        ref MCArmorModuleUserChangedEvent args)
    {
        if (_net.IsClient || args.OldUser == args.NewUser)
            return;

        ClearZoom(entity, args.OldUser);
    }

    private void OnContainerRemoved(
        Entity<MCModuleBinocularComponent> entity,
        ref EntGotRemovedFromContainerMessage args)
    {
        if (_net.IsClient || !TryComp<MCArmorModularClothingComponent>(args.Container.Owner, out var armor) ||
            armor.ContainerId != args.Container.ID)
            return;

        ClearZoom(entity, armor.CurrentUser);
    }

    private void ClearZoom(EntityUid module, EntityUid? wearer)
    {
        if (TryComp<MCModuleBinocularActiveComponent>(wearer, out var active) && active.Module == module)
            RemCompDeferred<MCModuleBinocularActiveComponent>(wearer.Value);
    }

    private void OnActiveInit(Entity<MCModuleBinocularActiveComponent> entity, ref MapInitEvent args)
    {
        _contentEye.SetMaxZoom(entity, entity.Comp.Zoom);
        _contentEye.SetZoom(entity, entity.Comp.Zoom);

        Refresh(entity);
        SetToggled(entity, true);
    }

    private void OnActiveRemove(Entity<MCModuleBinocularActiveComponent> entity, ref ComponentRemove args)
    {
        _contentEye.SetMaxZoom(entity, Vector2.One);
        _contentEye.SetZoom(entity, Vector2.One);

        _contentEye.ResetZoom(entity);

        Refresh(entity);
        SetToggled(entity, false);
    }

    private void OnActiveMove(Entity<MCModuleBinocularActiveComponent> entity, ref MoveEvent args)
    {
        if (entity.Comp.CanMove)
            return;

        if ((args.NewPosition.Position - args.OldPosition.Position).Length() <= 0.05f)
            return;

        RemCompDeferred<MCModuleBinocularActiveComponent>(entity);
    }

    private static void OnActiveGetEyeOffset(Entity<MCModuleBinocularActiveComponent> entity, ref GetEyeOffsetEvent args) =>
        args.Offset += entity.Comp.Offset;

    private void OnActiveShoot(Entity<MCModuleBinocularActiveComponent> entity, ref BeforeAttemptShootEvent args) =>
        RemCompDeferred<MCModuleBinocularActiveComponent>(entity);

    private void Refresh(EntityUid uid)
    {
        if (TryComp<EyeComponent>(uid, out var eye))
            _contentEye.UpdateEyeOffset((uid, eye));
    }

    private void SetToggled(Entity<MCModuleBinocularActiveComponent> entity, bool value)
    {
        foreach (var action in _rmcActions.GetActionsWithEvent<MCModuleBinocularActionEvent>(entity))
            _actions.SetToggled((action, action), value);
    }
}
