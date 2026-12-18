using System.Numerics;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared.Actions;
using Content.Shared.Damage;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Throwing;
using Robust.Shared.Containers;
using Robust.Shared.Maths;
using Robust.Shared.Network;
using Robust.Shared.Physics.Components;

namespace Content.Shared._MC.Xeno.Abilities.Praetorian.Oppressor;

public sealed class MCXenoOppressorThrowSystem : EntitySystem
{
    private const string HeldSlot = "oppressor_throw";
    private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(10);

    [Dependency] private readonly DamageableSystem _damage = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;
    [Dependency] private readonly SharedContainerSystem _containers = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly ThrowingSystem _throwing = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoOppressorThrowComponent, MCXenoOppressorThrowActionEvent>(OnAction);
        SubscribeLocalEvent<MCXenoOppressorThrowComponent, MoveEvent>(OnMove);
        SubscribeLocalEvent<MCXenoOppressorThrowComponent, MobStateChangedEvent>(OnMobState);
        SubscribeLocalEvent<MCXenoOppressorThrowComponent, EntRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<MCXenoOppressorThrowComponent, RefreshMovementSpeedModifiersEvent>(OnSpeed);
        SubscribeLocalEvent<MCXenoOppressorThrowComponent, ActionRemovedEvent>(OnActionRemoved);
        SubscribeLocalEvent<MCXenoOppressorThrownItemComponent, ThrowDoHitEvent>(OnImpact);
        SubscribeLocalEvent<MCXenoOppressorThrownItemComponent, StopThrowEvent>(OnThrowStopped);
    }

    private void OnAction(Entity<MCXenoOppressorThrowComponent> oppressor, ref MCXenoOppressorThrowActionEvent args)
    {
        if (_net.IsClient || args.Handled)
            return;

        if (oppressor.Comp.Held is { } held)
        {
            var from = _transform.GetMapCoordinates(oppressor);
            var to = _transform.ToMapCoordinates(args.Target);
            if (from.MapId != to.MapId || from.Position == to.Position)
                return;

            var size = GetWeightClass(held);
            if (!Release(oppressor))
                return;

            var impact = EnsureComp<MCXenoOppressorThrownItemComponent>(held);
            impact.Source = oppressor.Owner;
            impact.Damage = Math.Min(size * 15, 90);
            impact.Hit = false;
            var delta = to.Position - from.Position;
            var range = MathF.Min(delta.Length(), MathF.Max(2f, 11f - size * 2f));
            _throwing.TryThrow(held, delta / delta.Length() * range, 8f, oppressor.Owner,
                recoil: false, compensateFriction: true);

            if (!HasComp<ThrownItemComponent>(held))
                RemCompDeferred<MCXenoOppressorThrownItemComponent>(held);

            args.Handled = true;
            return;
        }

        if (args.Entity is not { } item || !HasComp<ItemComponent>(item) || !HasComp<PhysicsComponent>(item) ||
            HasComp<MobStateComponent>(item) || Transform(item).Anchored ||
            _containers.TryGetContainingContainer(item, out _) ||
            !_interaction.InRangeUnobstructed(oppressor.Owner, item, 1.5f) || !_plasma.HasPlasma(oppressor, 50))
        {
            return;
        }

        var slot = _containers.EnsureContainer<ContainerSlot>(oppressor, HeldSlot);
        if (!_containers.Insert(item, slot))
            return;

        _plasma.RemovePlasma(oppressor.Owner, 50);
        oppressor.Comp.Held = item;
        oppressor.Comp.Action = args.Action;
        oppressor.Comp.Stepped = false;
        Dirty(oppressor);
        _movement.RefreshMovementSpeedModifiers(oppressor);
        _actions.SetToggled(args.Action.AsNullable(), true);
        args.Handled = true;
    }

    private int GetWeightClass(EntityUid uid)
    {
        return Comp<ItemComponent>(uid).Size.Id switch
        {
            "Tiny" => 1,
            "Small" => 2,
            "Normal" => 3,
            "Large" => 4,
            "Huge" => 5,
            _ => 6,
        };
    }

    private bool Release(Entity<MCXenoOppressorThrowComponent> oppressor)
    {
        var held = oppressor.Comp.Held;
        Clear(oppressor);
        return held is { } item && _containers.TryGetContainer(oppressor, HeldSlot, out var slot) &&
               _containers.Remove(item, slot, force: true);
    }

    private void Clear(Entity<MCXenoOppressorThrowComponent> oppressor)
    {
        oppressor.Comp.Held = null;
        if (oppressor.Comp.Action is { } action && !TerminatingOrDeleted(action))
        {
            _actions.SetToggled(action, false);
            _actions.SetCooldown(action, Cooldown);
        }

        oppressor.Comp.Action = null;
        Dirty(oppressor);
        _movement.RefreshMovementSpeedModifiers(oppressor);
    }

    private void OnSpeed(Entity<MCXenoOppressorThrowComponent> oppressor, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (oppressor.Comp.Held is not null)
            args.ModifySpeed(0.6f, 0.6f);
    }

    private void OnMove(Entity<MCXenoOppressorThrowComponent> oppressor, ref MoveEvent args)
    {
        if (_net.IsClient || oppressor.Comp.Held is null)
            return;

        var from = args.OldPosition;
        var to = args.NewPosition;
        if (from.EntityId == to.EntityId && from.Position.Floored() == to.Position.Floored())
            return;

        if (oppressor.Comp.Stepped)
            Release(oppressor);
        else
            oppressor.Comp.Stepped = true;
    }

    private void OnMobState(Entity<MCXenoOppressorThrowComponent> oppressor, ref MobStateChangedEvent args)
    {
        if (_net.IsServer && oppressor.Comp.Held is not null && args.NewMobState != MobState.Alive)
            Release(oppressor);
    }

    private void OnRemoved(Entity<MCXenoOppressorThrowComponent> oppressor, ref EntRemovedFromContainerMessage args)
    {
        if (_net.IsServer && oppressor.Comp.Held == args.Entity)
            Clear(oppressor);
    }

    private void OnActionRemoved(Entity<MCXenoOppressorThrowComponent> oppressor, ref ActionRemovedEvent args)
    {
        if (_net.IsServer && oppressor.Comp.Action == args.Action)
            Release(oppressor);
    }

    private void OnImpact(Entity<MCXenoOppressorThrownItemComponent> item, ref ThrowDoHitEvent args)
    {
        if (_net.IsClient || item.Comp.Hit || _hive.FromSameHive(item.Comp.Source, args.Target))
            return;

        item.Comp.Hit = true;
        var damage = new DamageSpecifier { DamageDict = { ["MCBrute"] = item.Comp.Damage } };
        _damage.TryChangeDamage(args.Target, damage, origin: item.Comp.Source, tool: item);
    }

    private void OnThrowStopped(Entity<MCXenoOppressorThrownItemComponent> item, ref StopThrowEvent args)
    {
        if (_net.IsServer)
            RemCompDeferred<MCXenoOppressorThrownItemComponent>(item);
    }
}
