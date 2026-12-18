using System.Numerics;
using Content.Shared._MC.StatusEffects.SlowdownStacks;
using Content.Shared._MC.StatusEffects.Stun;
using Content.Shared._MC.Vehicle.Operated.Components;
using Content.Shared._MC.Xeno.Construction;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.Damage;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.King.Conqueror;

public sealed class MCXenoObliterationSystem : EntitySystem
{
    private static readonly Vector2[] Adjacent = [Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY];
    private static readonly TimeSpan StrikeDelay = TimeSpan.FromSeconds(0.35);
    private static readonly TimeSpan Debuff = TimeSpan.FromSeconds(1.2);
    private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(20);

    [Dependency] private readonly ActionBlockerSystem _blocker = null!;
    [Dependency] private readonly DamageableSystem _damage = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSlowdownStacksSystem _slowdown = null!;
    [Dependency] private readonly MCStunSystem _stun = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly MCXenoConquerorSystem _conqueror = null!;
    [Dependency] private readonly MCXenoConstructionSystem _construction = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly MobStateSystem _mobState = null!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly SharedMeleeWeaponSystem _melee = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;
    [Dependency] private readonly SharedStunSystem _sharedStun = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoObliterationComponent, MCXenoObliterationActionEvent>(OnAction);
        SubscribeLocalEvent<MCXenoObliterationComponent, MobStateChangedEvent>(OnMobState);
        SubscribeLocalEvent<MCXenoObliterationComponent, ActionRemovedEvent>(OnActionRemoved);
        SubscribeLocalEvent<MCXenoObliterationComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<MCXenoObliterationComponent, RefreshMovementSpeedModifiersEvent>(OnSpeed);
        SubscribeLocalEvent<MCXenoObliterationComponent, UpdateCanMoveEvent>(OnCanMove);
        SubscribeLocalEvent<MCXenoObliterationComponent, BeforeDamageChangedEvent>(OnDamage);
        SubscribeLocalEvent<MCXenoObliterationComponent, AttackAttemptEvent>(OnAttackAttempt);
    }

    private void OnAction(Entity<MCXenoObliterationComponent> king, ref MCXenoObliterationActionEvent args)
    {
        if (_net.IsClient || args.Handled || king.Comp.Striking || !CanCharge(king))
            return;

        args.Handled = true;
        if (king.Comp.Charging)
        {
            StartStrikes(king);
            return;
        }

        const int cost = 150;
        if (!_plasma.HasPlasma(king, cost))
        {
            _popup.PopupEntity(Loc.GetString("mc-xeno-primordial-shot-no-plasma"), king, king);
            return;
        }

        _plasma.RemovePlasma(king.Owner, cost);
        king.Comp.PreviousPlasmaRegenLimit = _plasma.SetPassiveRegenLimit(king.Owner, 0);
        king.Comp.Action = args.Action;
        king.Comp.Charging = true;
        king.Comp.Started = _timing.CurTime;
        king.Comp.Map = Transform(king).MapID;
        _actions.SetToggled(args.Action.AsNullable(), true);
        _popup.PopupEntity(Loc.GetString("mc-xeno-obliteration-charge"), king, king);
        Refresh(king);
    }

    private bool CanCharge(EntityUid king)
    {
        return _blocker.CanMove(king) && !_conqueror.IsBlocking(king);
    }

    private void StartStrikes(Entity<MCXenoObliterationComponent> king)
    {
        var radius = MathF.Min(3f, MathF.Floor((float) (_timing.CurTime - king.Comp.Started).TotalSeconds));
        var center = Transform(king).Coordinates;
        foreach (var victim in _lookup.GetEntitiesInRange<MobStateComponent>(center, radius))
        {
            if (CanStrike(king, victim.Owner) && !_mobState.IsDead(victim) &&
                _interaction.InRangeUnobstructed(king.Owner, victim.Owner, radius))
            {
                king.Comp.Targets.Enqueue(victim.Owner);
            }
        }

        foreach (var vehicle in _lookup.GetEntitiesInRange<MCVehicleOperatedComponent>(center, radius))
        {
            if (CanStrike(king, vehicle.Owner) &&
                _interaction.InRangeUnobstructed(king.Owner, vehicle.Owner, radius))
            {
                king.Comp.Targets.Enqueue(vehicle.Owner);
            }
        }

        king.Comp.Charging = false;
        if (king.Comp.Targets.Count == 0)
        {
            End(king, startCooldown: false);
            return;
        }

        king.Comp.Striking = true;
        king.Comp.NextStrike = _timing.CurTime;
        Refresh(king);
    }

    private bool CanStrike(Entity<MCXenoObliterationComponent> king, EntityUid victim)
    {
        return victim != king.Owner && !TerminatingOrDeleted(victim) &&
               Transform(victim).MapID == king.Comp.Map && !_hive.FromSameHive(king.Owner, victim);
    }

    private void OnSpeed(Entity<MCXenoObliterationComponent> king, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (king.Comp.Charging)
            args.ModifySpeed(0.5f, 0.5f);
    }

    private static void OnCanMove(Entity<MCXenoObliterationComponent> king, ref UpdateCanMoveEvent args)
    {
        if (king.Comp.Striking)
            args.Cancel();
    }

    private static void OnAttackAttempt(Entity<MCXenoObliterationComponent> king, ref AttackAttemptEvent args)
    {
        if (king.Comp.Striking)
            args.Cancel();
    }

    private static void OnDamage(Entity<MCXenoObliterationComponent> king, ref BeforeDamageChangedEvent args)
    {
        if (king.Comp.Striking && args.Damage.GetTotal() > 0)
            args.Cancelled = true;
    }

    private void OnMobState(Entity<MCXenoObliterationComponent> king, ref MobStateChangedEvent args)
    {
        if (_net.IsServer && args.NewMobState != MobState.Alive && (king.Comp.Charging || king.Comp.Striking))
            End(king);
    }

    private void OnActionRemoved(Entity<MCXenoObliterationComponent> king, ref ActionRemovedEvent args)
    {
        if (_net.IsServer && king.Comp.Action == args.Action && !TerminatingOrDeleted(king))
            End(king, startCooldown: false);
    }

    private void OnShutdown(Entity<MCXenoObliterationComponent> king, ref ComponentShutdown args)
    {
        if (_net.IsServer && !TerminatingOrDeleted(king) && (king.Comp.Charging || king.Comp.Striking))
            End(king, startCooldown: false);
    }

    private void Refresh(Entity<MCXenoObliterationComponent> king)
    {
        Dirty(king);
        _movement.RefreshMovementSpeedModifiers(king);
        _blocker.UpdateCanMove(king);
    }

    private void End(Entity<MCXenoObliterationComponent> king, bool startCooldown = true)
    {
        king.Comp.Striking = false;
        king.Comp.Charging = false;
        king.Comp.Targets.Clear();

        if (king.Comp.PreviousPlasmaRegenLimit is { } previous)
        {
            _plasma.SetPassiveRegenLimit(king.Owner, previous);
            king.Comp.PreviousPlasmaRegenLimit = null;
        }

        if (king.Comp.Action is { } action && !TerminatingOrDeleted(action))
        {
            _actions.SetToggled(action, false);
            if (startCooldown)
                _actions.SetCooldown(action, Cooldown);
        }

        king.Comp.Action = null;
        Refresh(king);
    }

    private void Strike(Entity<MCXenoObliterationComponent> king)
    {
        while (king.Comp.Targets.TryDequeue(out var victim))
        {
            if (!CanStrike(king, victim) || _mobState.IsDead(victim))
                continue;

            var position = _transform.GetMapCoordinates(victim);
            foreach (var offset in Adjacent)
            {
                var step = new MapCoordinates(position.Position + offset, position.MapId);
                if (!_construction.CanPlace(king, _transform.ToCoordinates(step), out _, needsWeeds: false))
                    continue;

                _transform.SetMapCoordinates(king, step);
                break;
            }

            Spawn("MCEffectWraithWarp", position);
            var damage = _melee.GetDamage(king, king) * 1.2f;
            _damage.TryChangeDamage(victim, damage, origin: king, tool: king, armorPiercing: 15);
            if (HasComp<MobStateComponent>(victim))
            {
                _sharedStun.TrySlowdown(victim, Debuff, true, 0f, 0f);
                _stun.Stagger(victim, Debuff);
                _slowdown.AdjustSlowdown(victim, 1.2f);
            }

            if (king.Comp.Targets.Count > 0)
            {
                king.Comp.NextStrike = _timing.CurTime + StrikeDelay;
                return;
            }

            break;
        }

        End(king);
    }

    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<MCXenoObliterationComponent>();
        while (query.MoveNext(out var uid, out var obliteration))
        {
            if (!obliteration.Charging && !obliteration.Striking)
                continue;

            if (TerminatingOrDeleted(obliteration.Action) ||
                _actions.GetAction(obliteration.Action, false) is not { } action || action.Comp.AttachedEntity != uid)
            {
                End((uid, obliteration), startCooldown: false);
                continue;
            }

            if (Transform(uid).MapID != obliteration.Map || obliteration.Charging && !CanCharge(uid))
            {
                End((uid, obliteration));
                continue;
            }

            if (obliteration.Striking && _timing.CurTime >= obliteration.NextStrike)
                Strike((uid, obliteration));
        }
    }
}
