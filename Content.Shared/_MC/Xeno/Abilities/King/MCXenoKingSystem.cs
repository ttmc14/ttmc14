using System.Numerics;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.King;

public sealed partial class MCXenoKingSystem : EntitySystem
{
    private static readonly TimeSpan BeamCooldown = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan BeamInterval = TimeSpan.FromSeconds(0.3);
    private static readonly SoundSpecifier NightfallSound = new SoundPathSpecifier("/Audio/_MC/Effects/nightfall.ogg");

    [Dependency] private readonly ActionBlockerSystem _blockers = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly MCXenoKingEffectsSystem _effects = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;
    [Dependency] private readonly SharedAudioSystem _audio = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoKingComponent, MCXenoKingActionEvent>(OnAction);
        SubscribeLocalEvent<MCXenoKingComponent, MCXenoKingOffGuardActionEvent>(OnOffGuard);
        SubscribeLocalEvent<MCXenoKingComponent, MCXenoKingRoarActionEvent>(OnRoar);
        SubscribeLocalEvent<MCXenoKingComponent, MCXenoKingWindupEvent>(OnWindupFinished);
        SubscribeLocalEvent<MCXenoKingComponent, UpdateCanMoveEvent>(OnCanMove);
        SubscribeLocalEvent<MCXenoKingComponent, AttackAttemptEvent>(OnAttackAttempt);
        SubscribeLocalEvent<MCXenoKingComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<MCXenoKingComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnAction(Entity<MCXenoKingComponent> king, ref MCXenoKingActionEvent args)
    {
        if (_net.IsClient || args.Handled)
            return;

        if (args.Cast == MCXenoKingCast.ZeroForm && king.Comp.BeamAction is not null)
        {
            StopBeam(king);
            return;
        }

        if (!CanStart(king))
            return;

        switch (args.Cast)
        {
            case MCXenoKingCast.Nightfall:
                if (!TrySpend(king, 100))
                    return;

                _audio.PlayPvs(NightfallSound, king);
                RaiseLocalEvent(new MCXenoKingNightfallEvent(king.Owner));
                args.Handled = true;
                break;
            case MCXenoKingCast.Petrify:
                args.Handled = TryWindup(king, args.Action, args.Cast, 100, 2, locked: true);
                break;
            case MCXenoKingCast.ZeroForm:
                args.Handled = TryWindup(king, args.Action, args.Cast, 25, 2, locked: true);
                break;
            case MCXenoKingCast.PsychicSummon:
                if (HasSummonTargets(king) &&
                    TryWindup(king, args.Action, args.Cast, 900, 10, locked: false))
                {
                    AnnounceSummon(king);
                    var started = new MCXenoKingSummonStartedEvent(king);
                    RaiseLocalEvent(ref started);
                    args.Handled = true;
                }

                break;
        }
    }

    private void OnOffGuard(Entity<MCXenoKingComponent> king, ref MCXenoKingOffGuardActionEvent args)
    {
        if (_net.IsClient || args.Handled || !CanStart(king) ||
            !IsEnemyHuman(king, args.Target) ||
            !_interaction.InRangeUnobstructed(king.Owner, args.Target, 8f) ||
            !TrySpend(king, 100))
        {
            return;
        }

        args.Handled = true;
        _effects.OffGuard(args.Target);
        _popup.PopupEntity(Loc.GetString("mc-xeno-king-off-guard-hit"), args.Target, args.Target);
    }

    private void OnRoar(Entity<MCXenoKingComponent> king, ref MCXenoKingRoarActionEvent args)
    {
        if (_net.IsClient || args.Handled || !CanStart(king) ||
            !TryGetDirection(king, args.Target, out _))
        {
            return;
        }

        args.Handled = TryWindup(king, args.Action, MCXenoKingCast.ShatteringRoar, 225, 1.2, true, args.Target);
    }

    private bool CanStart(Entity<MCXenoKingComponent> king)
    {
        return king.Comp.WindupAction is null && king.Comp.BeamAction is null && _mobs.IsAlive(king);
    }

    private bool TrySpend(EntityUid king, int cost)
    {
        if (!_plasma.HasPlasma(king, cost))
        {
            _popup.PopupEntity(Loc.GetString("mc-xeno-primordial-shot-no-plasma"), king, king);
            return false;
        }

        _plasma.RemovePlasma(king, cost);
        return true;
    }

    private bool TryWindup(
        Entity<MCXenoKingComponent> king,
        EntityUid action,
        MCXenoKingCast cast,
        int cost,
        double seconds,
        bool locked,
        EntityCoordinates? destination = null)
    {
        if (!_plasma.HasPlasma(king, cost))
        {
            _popup.PopupEntity(Loc.GetString("mc-xeno-primordial-shot-no-plasma"), king, king);
            return false;
        }

        var target = GetNetCoordinates(destination ?? Transform(king).Coordinates);
        var finished = new MCXenoKingWindupEvent(GetNetEntity(action), cast, target);
        var arguments = new DoAfterArgs(EntityManager, king, TimeSpan.FromSeconds(seconds), finished, king)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            RequireCanInteract = true,
        };
        if (!_doAfter.TryStartDoAfter(arguments, out var windup))
            return false;

        king.Comp.WindupAction = action;
        if (cast == MCXenoKingCast.PsychicSummon)
            king.Comp.SummonWindup = windup;
        SetMovementLock(king, locked);
        _actions.SetToggled(action, true);
        return true;
    }

    private void OnWindupFinished(Entity<MCXenoKingComponent> king, ref MCXenoKingWindupEvent args)
    {
        var action = GetEntity(args.Action);
        if (_net.IsClient || args.Handled || king.Comp.WindupAction != action)
        {
            return;
        }

        args.Handled = true;
        ClearWindup(king);
        if (!HasAction(king, action))
            return;

        if (args.Cancelled || !_mobs.IsAlive(king))
        {
            _actions.SetCooldown(action, TimeSpan.FromSeconds(args.Cast == MCXenoKingCast.PsychicSummon ? 5 : 10));
            return;
        }

        switch (args.Cast)
        {
            case MCXenoKingCast.Petrify:
                if (Petrify(king))
                    _actions.SetCooldown(action, TimeSpan.FromSeconds(30));
                break;
            case MCXenoKingCast.PsychicSummon:
                if (Summon(king))
                    _actions.SetCooldown(action, TimeSpan.FromMinutes(10));
                break;
            case MCXenoKingCast.ShatteringRoar:
                if (TryGetDirection(king, GetCoordinates(args.Destination), out var direction) && TrySpend(king, 225))
                {
                    ShatteringRoar(king, direction);
                    _actions.SetCooldown(action, TimeSpan.FromSeconds(45));
                }

                break;
            case MCXenoKingCast.ZeroForm:
                king.Comp.BeamAction = action;
                king.Comp.BeamOrigin = _transform.GetMapCoordinates(king);
                king.Comp.BeamHeading = _transform.GetWorldRotation(king);
                king.Comp.NextBeamPulse = _timing.CurTime;
                _actions.SetToggled(action, true);
                break;
        }
    }

    /// <summary>
    /// Cancels a King's active Psychic Summon before hive members are moved.
    /// </summary>
    /// <returns>Whether a summon was being channeled.</returns>
    public bool TryCancelPsychicSummon(Entity<MCXenoKingComponent?> king)
    {
        if (_net.IsClient || !Resolve(king, ref king.Comp, false) || king.Comp.SummonWindup is not { } windup)
            return false;

        _doAfter.Cancel(windup);
        _popup.PopupEntity(Loc.GetString("mc-xeno-king-summon-cancelled"), king, king);
        return true;
    }

    private bool HasAction(EntityUid king, EntityUid action)
    {
        return !TerminatingOrDeleted(action) &&
               _actions.GetAction(action, false) is { } entry && entry.Comp.AttachedEntity == king;
    }

    private void ClearWindup(Entity<MCXenoKingComponent> king)
    {
        if (king.Comp.WindupAction is { } action && !TerminatingOrDeleted(action))
            _actions.SetToggled(action, false);

        king.Comp.WindupAction = null;
        king.Comp.SummonWindup = null;
        SetMovementLock(king, false);
    }

    private void StopBeam(Entity<MCXenoKingComponent> king)
    {
        if (king.Comp.BeamAction is { } action && HasAction(king, action))
        {
            _actions.SetToggled(action, false);
            _actions.SetCooldown(action, BeamCooldown);
        }

        king.Comp.BeamAction = null;
    }

    private void SetMovementLock(Entity<MCXenoKingComponent> king, bool locked)
    {
        if (king.Comp.MovementLocked == locked)
            return;

        king.Comp.MovementLocked = locked;
        Dirty(king);
        _blockers.UpdateCanMove(king);
    }

    private static void OnCanMove(Entity<MCXenoKingComponent> king, ref UpdateCanMoveEvent args)
    {
        if (king.Comp.MovementLocked)
            args.Cancel();
    }

    private static void OnAttackAttempt(Entity<MCXenoKingComponent> king, ref AttackAttemptEvent args)
    {
        if (king.Comp.MovementLocked)
            args.Cancel();
    }

    private void OnMobStateChanged(Entity<MCXenoKingComponent> king, ref MobStateChangedEvent args)
    {
        if (_net.IsClient || args.NewMobState == MobState.Alive)
            return;

        ClearWindup(king);
        StopBeam(king);
    }

    private void OnShutdown(Entity<MCXenoKingComponent> king, ref ComponentShutdown args)
    {
        if (_net.IsClient || TerminatingOrDeleted(king))
            return;

        ClearWindup(king);
        StopBeam(king);
    }

    private bool IsEnemyHuman(EntityUid king, EntityUid target)
    {
        return HasComp<HumanoidAppearanceComponent>(target) &&
               !TerminatingOrDeleted(target) && !_mobs.IsDead(target) && !_hive.FromSameHive(king, target);
    }

    private bool TryGetDirection(EntityUid king, EntityCoordinates destination, out Vector2 direction)
    {
        var origin = _transform.GetMapCoordinates(king);
        var target = _transform.ToMapCoordinates(destination);
        var delta = target.Position - origin.Position;

        direction = Vector2.Zero;
        if (target.MapId != origin.MapId || delta.LengthSquared() < 0.01f)
            return false;

        direction = Vector2.Normalize(delta);
        return true;
    }

    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<MCXenoKingComponent>();
        while (query.MoveNext(out var uid, out var king))
        {
            if (king.WindupAction is { } windingUp && !HasAction(uid, windingUp))
                ClearWindup((uid, king));

            if (king.BeamAction is not { } beam)
                continue;

            if (!HasAction(uid, beam) || _transform.GetMapCoordinates(uid) != king.BeamOrigin ||
                _transform.GetWorldRotation(uid) != king.BeamHeading || !_plasma.HasPlasma(uid, 25))
            {
                StopBeam((uid, king));
                continue;
            }

            if (_timing.CurTime < king.NextBeamPulse)
                continue;

            _plasma.RemovePlasma(uid, 25);
            king.NextBeamPulse = _timing.CurTime + BeamInterval;
            FireBeam((uid, king));
        }
    }
}
