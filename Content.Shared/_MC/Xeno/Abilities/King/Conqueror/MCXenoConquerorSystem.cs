using System.Numerics;
using Content.Shared._MC.Knockback;
using Content.Shared._MC.StatusEffects.Stun;
using Content.Shared._MC.Xeno.Construction;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._RMC14.Xenonids.Weeds;
using Content.Shared.ActionBlocker;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Systems;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Map;
using Robust.Shared.Physics.Events;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.King.Conqueror;

public sealed partial class MCXenoConquerorSystem : MCXenoAbilitySystem
{
    private static readonly TimeSpan DoubleTapWindow = TimeSpan.FromSeconds(0.25);
    private const float DominationRange = 5f;
    private static readonly string[] BlockedDamageTypes = ["MCBrute", "MCBurn"];
    private TimeSpan _nextRecovery;

    [Dependency] private readonly ActionBlockerSystem _blocker = null!;
    [Dependency] private readonly DamageableSystem _damage = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly MCKnockbackSystem _knockback = null!;
    [Dependency] private readonly MCStunSystem _stun = null!;
    [Dependency] private readonly MCXenoConstructionSystem _construction = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCXenoConquerorComponent, MCXenoConquerorDashActionEvent>(OnDashToggle);
        SubscribeLocalEvent<MCXenoConquerorComponent, MCXenoConquerorEnduranceActionEvent>(OnEnduranceToggle);
        SubscribeLocalEvent<MCXenoConquerorComponent, MCXenoConquerorWillActionEvent>(OnWillToggle);
        SubscribeLocalEvent<MCXenoConquerorComponent, MCXenoConquerorDominationActionEvent>(OnDomination);
        SubscribeLocalEvent<MCXenoConquerorComponent, MCXenoConquerorDominationDoAfterEvent>(OnDominationFinished);
        SubscribeLocalEvent<MCXenoConquerorComponent, MoveInputEvent>(OnMoveInput);
        SubscribeLocalEvent<MCXenoConquerorComponent, DamageModifyEvent>(OnDamageModify);
        SubscribeLocalEvent<MCXenoConquerorComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<MCXenoConquerorComponent, MeleeAttackReadyEvent>(OnAttackReady);
        SubscribeLocalEvent<MCXenoConquerorAirborneComponent, PreventCollideEvent>(OnAirborneCollide);
        SubscribeLocalEvent<MCXenoConquerorComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<MCXenoConquerorComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (Net.IsClient)
            return;

        UpdateCombos();
        UpdateAirborne();
        if (_timing.CurTime < _nextRecovery)
            return;

        _nextRecovery = _timing.CurTime + TimeSpan.FromSeconds(1);
        var query = EntityQueryEnumerator<MCXenoConquerorComponent, AffectableByWeedsComponent>();
        while (query.MoveNext(out var king, out var conqueror, out var weeds))
        {
            if (!weeds.OnXenoWeeds || conqueror.Endurance >= conqueror.MaxEndurance || IsDead(king))
                continue;

            conqueror.Endurance = MathF.Min(conqueror.MaxEndurance, conqueror.Endurance + 31f);
            if (conqueror.Endurance >= conqueror.MaxEndurance)
                conqueror.BlockBroken = false;

            Dirty(king, conqueror);
        }
    }

    private void OnDashToggle(Entity<MCXenoConquerorComponent> king, ref MCXenoConquerorDashActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (Net.IsClient)
            return;

        king.Comp.DashEnabled = !king.Comp.DashEnabled;
        king.Comp.LastDirection = MoveButtons.None;
        Actions.SetToggled(args.Action.AsNullable(), king.Comp.DashEnabled);
    }

    private void OnMoveInput(Entity<MCXenoConquerorComponent> king, ref MoveInputEvent args)
    {
        if (Net.IsClient || !king.Comp.DashEnabled || king.Comp.Blocking || !args.Entity.Comp.CanMove)
            return;

        var pressing = args.Entity.Comp.HeldMoveButtons & ~args.OldMovement & MoveButtons.AnyDirection;
        var direction = pressing switch
        {
            MoveButtons.Up => Vector2.UnitY,
            MoveButtons.Down => -Vector2.UnitY,
            MoveButtons.Left => -Vector2.UnitX,
            MoveButtons.Right => Vector2.UnitX,
            _ => Vector2.Zero,
        };
        if (direction == Vector2.Zero)
            return;

        var time = _timing.CurTime;
        var doubleTap = king.Comp.LastDirection == pressing && time - king.Comp.LastTap <= DoubleTapWindow;
        king.Comp.LastDirection = pressing;
        king.Comp.LastTap = time;

        const int cost = 15;
        if (!doubleTap || time < king.Comp.NextDash || !_plasma.HasPlasma(king, cost))
            return;

        king.Comp.NextDash = time + TimeSpan.FromSeconds(3.5);
        _plasma.RemovePlasma(king.Owner, cost);
        _knockback.Knockback(king, args.Entity.Comp.RelativeRotation.RotateVec(direction), 2f, 10f);
    }

    private void OnEnduranceToggle(Entity<MCXenoConquerorComponent> king, ref MCXenoConquerorEnduranceActionEvent args)
    {
        if (args.Handled || king.Comp.BlockBroken || !TryUseAction(king, args.Action))
            return;

        args.Handled = true;

        if (Net.IsServer)
            SetBlocking(king, !king.Comp.Blocking);
    }

    private void SetBlocking(Entity<MCXenoConquerorComponent> king, bool blocking)
    {
        if (king.Comp.Blocking == blocking)
            return;

        king.Comp.Blocking = blocking;
        ActionSetToggled<MCXenoConquerorEnduranceActionEvent>(king, blocking);
        _movement.RefreshMovementSpeedModifiers(king);
        Dirty(king);
    }

    private void OnRefreshSpeed(Entity<MCXenoConquerorComponent> king, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (king.Comp.Blocking)
            args.ModifySpeed(0.55f, 0.55f);
    }

    private void OnMobStateChanged(Entity<MCXenoConquerorComponent> king, ref MobStateChangedEvent args)
    {
        if (Net.IsClient || args.NewMobState == MobState.Alive)
            return;

        ResetCombo(king);
        SetBlocking(king, false);
    }

    private void OnDamageModify(Entity<MCXenoConquerorComponent> king, ref DamageModifyEvent args)
    {
        if (!king.Comp.Blocking || _stun.IsParalyzed(king))
            return;

        var damage = new DamageSpecifier(args.Damage);
        var absorbed = 0f;
        foreach (var type in BlockedDamageTypes)
        {
            if (!damage.DamageDict.TryGetValue(type, out var incoming) || incoming <= 0)
                continue;

            damage.DamageDict[type] = incoming * 0.5f;
            absorbed += incoming.Float();
        }

        if (absorbed <= 0f)
            return;

        args.Damage = damage;

        if (Net.IsClient)
            return;

        king.Comp.Endurance = MathF.Max(0f, king.Comp.Endurance - absorbed);
        Dirty(king);
        if (king.Comp.Endurance > 0f)
            return;

        king.Comp.BlockBroken = true;
        SetBlocking(king, false);
        _stun.Paralyze(king, TimeSpan.FromSeconds(2));
    }

    /// <summary>
    /// Returns whether the Conqueror is currently guarding with Endurance.
    /// </summary>
    public bool IsBlocking(EntityUid uid)
    {
        return TryComp<MCXenoConquerorComponent>(uid, out var conqueror) && conqueror.Blocking;
    }

    private bool CanDominate(Entity<MCXenoConquerorComponent> king, EntityCoordinates target)
    {
        return !king.Comp.Blocking &&
               _blocker.CanMove(king) &&
               _transform.GetMapCoordinates(king) != _transform.ToMapCoordinates(target) &&
               _interaction.InRangeUnobstructed(king.Owner, target, DominationRange) &&
               _construction.CanPlace(king, target, out _, needsWeeds: false);
    }

    private void OnDomination(Entity<MCXenoConquerorComponent> king, ref MCXenoConquerorDominationActionEvent args)
    {
        if (args.Handled || !CanDominate(king, args.Target) || !CanUseAction(king, args.Action))
            return;

        var destination = GetNetCoordinates(args.Target);
        var finish = new MCXenoConquerorDominationDoAfterEvent(destination, GetNetEntity(args.Action));
        var doAfter = new DoAfterArgs(EntityManager, king, TimeSpan.FromSeconds(1.2), finish, king)
        {
            BreakOnMove = true,
            RequireCanInteract = true,
        };
        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnDominationFinished(
        Entity<MCXenoConquerorComponent> king,
        ref MCXenoConquerorDominationDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        var destination = GetCoordinates(args.Destination);
        var action = GetEntity(args.Action);
        if (!CanDominate(king, destination) || !TryUseAction(king, action))
            return;

        args.Handled = true;
        ActionStartUseDelay<MCXenoConquerorDominationActionEvent>(king, action);
        if (Net.IsClient)
            return;

        var origin = _transform.GetMapCoordinates(king);
        var target = _transform.ToMapCoordinates(destination);
        ServerSpawn("MCEffectWraithWarp", origin);
        _transform.SetMapCoordinates(king, target);
        ServerSpawn("MCEffectWraithWarp", target);

        var damage = GetDamage(king);
        foreach (var enemy in _lookup.GetEntitiesInRange<MobStateComponent>(target, 2f))
        {
            if (enemy.Owner == king.Owner || !ValidateTarget(king, enemy.Owner) ||
                !_interaction.InRangeUnobstructed(king.Owner, enemy.Owner, 2f))
            {
                continue;
            }

            _damage.TryChangeDamage(enemy.Owner, damage, origin: king, tool: king, armorPiercing: 15);
            _knockback.KnockbackFrom(enemy.Owner, king, 2f, 8f);
            _stun.Paralyze(enemy.Owner, TimeSpan.FromSeconds(0.8));
        }
    }
}
