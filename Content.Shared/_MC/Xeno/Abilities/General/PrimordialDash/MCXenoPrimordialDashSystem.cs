using System.Numerics;
using Content.Shared._MC.Knockback;
using Content.Shared._MC.StatusEffects.Stun;
using Content.Shared._MC.Stun.Events;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Throwing;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.General.PrimordialDash;

public sealed class MCXenoPrimordialDashSystem : EntitySystem
{
    private static readonly EntProtoId Trail = "MCXenoDancerDashAcid";
    private static readonly EntProtoId WeakTrail = "MCXenoDancerDashAcidWeak";
    private static readonly EntProtoId MissileAcid = "MCXenoMelterMissileAcid";
    private static readonly TimeSpan DashCooldown = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan MissileCooldown = TimeSpan.FromSeconds(60);

    [Dependency] private readonly ActionBlockerSystem _blocker = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCKnockbackSystem _knockback = null!;
    [Dependency] private readonly MCStunSystem _stun = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly SharedMapSystem _map = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoPrimordialDashComponent, MCXenoPrimordialDashActionEvent>(OnAction);
        SubscribeLocalEvent<MCXenoPrimordialDashComponent, MoveEvent>(OnMove);
        SubscribeLocalEvent<MCXenoPrimordialDashComponent, ThrowDoHitEvent>(OnHit);
        SubscribeLocalEvent<MCXenoPrimordialDashComponent, StopThrowEvent>(OnStop);
        SubscribeLocalEvent<MCXenoPrimordialDashComponent, MCStaggerEvent>(OnStagger);
        SubscribeLocalEvent<MCXenoPrimordialDashComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<MCXenoPrimordialDashComponent, RefreshMovementSpeedModifiersEvent>(OnSpeed);
    }

    private void OnAction(Entity<MCXenoPrimordialDashComponent> xeno, ref MCXenoPrimordialDashActionEvent args)
    {
        if (_net.IsClient || args.Handled || !_blocker.CanMove(xeno) ||
            xeno.Comp.Phase is MCXenoPrimordialDashPhase.Dashing or MCXenoPrimordialDashPhase.Missile)
        {
            return;
        }

        if (xeno.Comp.Phase == MCXenoPrimordialDashPhase.WaitingForRecast && _timing.CurTime >= xeno.Comp.Next)
        {
            Finish(xeno, DashCooldown);
            return;
        }

        var cost = args.Missile ? 100 : 250;
        if (!_plasma.HasPlasma(xeno, cost))
        {
            _popup.PopupEntity(Loc.GetString("mc-xeno-primordial-shot-no-plasma"), xeno, xeno);
            return;
        }

        if (args.Missile && xeno.Comp.Phase == MCXenoPrimordialDashPhase.Idle)
        {
            args.Handled = true;
            xeno.Comp.Action = args.Action;
            xeno.Comp.Phase = MCXenoPrimordialDashPhase.Charging;
            xeno.Comp.Level = 1;
            xeno.Comp.Next = _timing.CurTime + TimeSpan.FromSeconds(1.6);
            Refresh(xeno);
            return;
        }

        var origin = _transform.GetMapCoordinates(xeno);
        var aim = _transform.ToMapCoordinates(args.Target);
        var direction = aim.Position - origin.Position;
        if (origin.MapId != aim.MapId || direction.LengthSquared() < 0.01f)
            return;

        args.Handled = true;
        _plasma.RemovePlasma(xeno.Owner, cost);
        xeno.Comp.Action = args.Action;
        xeno.Comp.Hit = false;
        xeno.Comp.Recast = xeno.Comp.Phase == MCXenoPrimordialDashPhase.WaitingForRecast;
        xeno.Comp.Phase = args.Missile ? MCXenoPrimordialDashPhase.Missile : MCXenoPrimordialDashPhase.Dashing;
        xeno.Comp.Next = _timing.CurTime + TimeSpan.FromSeconds(2);
        xeno.Comp.LastTile = null;
        xeno.Comp.LastPosition = Transform(xeno).Coordinates;
        Refresh(xeno);
        if (!args.Missile)
            DropTrail(xeno);

        var range = args.Missile ? 7f : 6f;
        _knockback.Knockback(xeno, direction, MathF.Min(direction.Length(), range), 12f);
        if (!HasComp<ThrownItemComponent>(xeno))
            FinishFlight(xeno);
    }

    private void OnMove(Entity<MCXenoPrimordialDashComponent> xeno, ref MoveEvent args)
    {
        if (_net.IsClient || xeno.Comp.Phase != MCXenoPrimordialDashPhase.Dashing ||
            args.OldPosition == args.NewPosition)
        {
            return;
        }

        xeno.Comp.LastPosition = args.OldPosition;
        DropTrail(xeno);
    }

    private void DropTrail(Entity<MCXenoPrimordialDashComponent> xeno)
    {
        var transform = Transform(xeno);
        if (transform.GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var mapGrid))
            return;

        var tile = _map.TileIndicesFor(grid, mapGrid, transform.Coordinates);
        var coordinates = _map.GridTileToLocal(grid, mapGrid, tile);
        if (coordinates == xeno.Comp.LastTile)
            return;

        var acid = Spawn(xeno.Comp.Recast ? WeakTrail : Trail, coordinates);
        _hive.SetSameHive(xeno.Owner, acid);
        xeno.Comp.LastTile = coordinates;
    }

    private void OnHit(Entity<MCXenoPrimordialDashComponent> xeno, ref ThrowDoHitEvent args)
    {
        if (_net.IsClient || xeno.Comp.Phase != MCXenoPrimordialDashPhase.Dashing || xeno.Comp.Hit ||
            !HasComp<HumanoidAppearanceComponent>(args.Target) || _mobs.IsDead(args.Target) ||
            _hive.FromSameHive(xeno.Owner, args.Target))
        {
            return;
        }

        xeno.Comp.Hit = true;
        _stun.Paralyze(args.Target, TimeSpan.FromSeconds(xeno.Comp.Recast ? 0.25 : 0.5));
        if (xeno.Comp.LastPosition is { } behind &&
            _interaction.InRangeUnobstructed(args.Target, behind, 2f))
        {
            _transform.SetCoordinates(args.Target, behind);
        }
    }

    private void OnStop(Entity<MCXenoPrimordialDashComponent> xeno, ref StopThrowEvent args)
    {
        if (_net.IsServer && xeno.Comp.Phase is MCXenoPrimordialDashPhase.Dashing or MCXenoPrimordialDashPhase.Missile)
            xeno.Comp.Next = _timing.CurTime;
    }

    private void FinishFlight(Entity<MCXenoPrimordialDashComponent> xeno)
    {
        if (xeno.Comp.Phase == MCXenoPrimordialDashPhase.Missile)
        {
            Burst(xeno, xeno.Comp.Level - 1);
            return;
        }

        if (xeno.Comp.Phase != MCXenoPrimordialDashPhase.Dashing)
            return;

        if (xeno.Comp.Hit && !xeno.Comp.Recast)
        {
            xeno.Comp.Phase = MCXenoPrimordialDashPhase.WaitingForRecast;
            xeno.Comp.Next = _timing.CurTime + TimeSpan.FromSeconds(2);
            _popup.PopupEntity(Loc.GetString("mc-xeno-dancer-dash-recast"), xeno, xeno);
            Refresh(xeno);
            return;
        }

        Finish(xeno, DashCooldown);
    }

    private void OnStagger(Entity<MCXenoPrimordialDashComponent> xeno, ref MCStaggerEvent args)
    {
        if (_net.IsClient)
            return;

        if (xeno.Comp.Phase == MCXenoPrimordialDashPhase.Missile)
            Burst(xeno, Math.Max(0, xeno.Comp.Level - 2));

        if (xeno.Comp.Phase == MCXenoPrimordialDashPhase.Charging)
            ReleaseCharge(xeno, Math.Max(0, xeno.Comp.Level - 2));
    }

    private void OnMobStateChanged(Entity<MCXenoPrimordialDashComponent> xeno, ref MobStateChangedEvent args)
    {
        if (_net.IsServer && args.NewMobState != MobState.Alive && xeno.Comp.Phase != MCXenoPrimordialDashPhase.Idle)
            Finish(xeno, xeno.Comp.Level > 0 ? MissileCooldown : DashCooldown);
    }

    private void OnSpeed(Entity<MCXenoPrimordialDashComponent> xeno, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (xeno.Comp.Phase != MCXenoPrimordialDashPhase.Charging)
            return;

        var speed = xeno.Comp.Level switch { 1 => 0.75f, 2 => 0.9f, _ => 1.15f };
        args.ModifySpeed(speed, speed);
    }

    private void Refresh(Entity<MCXenoPrimordialDashComponent> xeno)
    {
        Dirty(xeno);
        _movement.RefreshMovementSpeedModifiers(xeno);
    }

    private void Finish(Entity<MCXenoPrimordialDashComponent> xeno, TimeSpan cooldown)
    {
        if (xeno.Comp.Action is { } action && !TerminatingOrDeleted(action))
            _actions.SetCooldown(action, cooldown);

        xeno.Comp.Action = null;
        xeno.Comp.Phase = MCXenoPrimordialDashPhase.Idle;
        xeno.Comp.Level = 0;
        Refresh(xeno);
    }

    private void ReleaseCharge(Entity<MCXenoPrimordialDashComponent> xeno, int radius)
    {
        if (!_plasma.HasPlasma(xeno, 100))
        {
            Finish(xeno, MissileCooldown);
            return;
        }

        _plasma.RemovePlasma(xeno.Owner, 100);
        Burst(xeno, radius);
    }

    private void Burst(Entity<MCXenoPrimordialDashComponent> xeno, int radius)
    {
        var transform = Transform(xeno);
        if (transform.GridUid is { } grid && TryComp<MapGridComponent>(grid, out var mapGrid))
        {
            var tile = _map.TileIndicesFor(grid, mapGrid, transform.Coordinates);
            for (var x = -radius; x <= radius; x++)
            {
                for (var y = -radius; y <= radius; y++)
                {
                    var coordinates = _map.GridTileToLocal(grid, mapGrid, tile + new Vector2i(x, y));
                    if ((x != 0 || y != 0) && !_interaction.InRangeUnobstructed(xeno.Owner, coordinates, 3.5f))
                        continue;

                    var acid = Spawn(MissileAcid, coordinates);
                    _hive.SetSameHive(xeno.Owner, acid);
                }
            }
        }

        Finish(xeno, MissileCooldown);
    }

    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<MCXenoPrimordialDashComponent>();
        while (query.MoveNext(out var uid, out var dash))
        {
            if (dash.Phase == MCXenoPrimordialDashPhase.Idle)
                continue;

            if (TerminatingOrDeleted(dash.Action))
            {
                Finish((uid, dash), TimeSpan.Zero);
                continue;
            }

            if (_timing.CurTime < dash.Next)
                continue;

            switch (dash.Phase)
            {
                case MCXenoPrimordialDashPhase.Charging when dash.Level < 3:
                    dash.Level++;
                    dash.Next = _timing.CurTime + TimeSpan.FromSeconds(dash.Level == 3 ? 2.5 : 1.6);
                    Refresh((uid, dash));
                    break;
                case MCXenoPrimordialDashPhase.Charging:
                    ReleaseCharge((uid, dash), 1);
                    break;
                case MCXenoPrimordialDashPhase.WaitingForRecast:
                    Finish((uid, dash), DashCooldown);
                    break;
                default:
                    FinishFlight((uid, dash));
                    break;
            }
        }
    }
}
