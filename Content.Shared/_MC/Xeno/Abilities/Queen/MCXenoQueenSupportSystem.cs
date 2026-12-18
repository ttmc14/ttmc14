using Content.Shared._MC.Armor.Core.Components;
using Content.Shared._MC.Armor.Core.Events;
using Content.Shared._MC.Xeno.Abilities.Queen.Screech;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared.Actions;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.Queen;

public sealed class MCXenoQueenSupportSystem : EntitySystem
{
    private static readonly TimeSpan ScreechDuration = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan PulseInterval = TimeSpan.FromSeconds(1);
    private const float ScreechRadius = 5f;
    private const float BulwarkRadius = 4f;

    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;
    [Dependency] private readonly SharedAudioSystem _audio = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoQueenSupportComponent, MCXenoQueenSupportActionEvent>(OnSupport);
        SubscribeLocalEvent<MCXenoQueenSupportComponent, MCXenoQueenGivePlasmaActionEvent>(OnGivePlasma);
        SubscribeLocalEvent<MCXenoQueenSupportComponent, MCXenoQueenScreechedEvent>(OnBasicScreech);
        SubscribeLocalEvent<MCXenoQueenSupportBuffComponent, GetMeleeDamageEvent>(OnFrenzyDamage);
        SubscribeLocalEvent<MCXenoQueenSupportBuffComponent, MCArmorModifyEvent>(OnBulwarkArmor);
    }

    private void OnSupport(Entity<MCXenoQueenSupportComponent> queen, ref MCXenoQueenSupportActionEvent args)
    {
        if (_net.IsClient || args.Handled || !_mobs.IsAlive(queen))
            return;

        if (args.Mode == MCXenoQueenSupportMode.Bulwark)
        {
            args.Handled = ToggleBulwark(queen, args.Action);
            return;
        }

        if (!TrySpend(queen, 300))
            return;

        args.Handled = true;
        var time = _timing.CurTime;
        var origin = _transform.GetMapCoordinates(queen);
        foreach (var ally in _lookup.GetEntitiesInRange<MobStateComponent>(origin, ScreechRadius))
        {
            if (ally.Owner == queen.Owner || !_hive.FromSameHive(queen.Owner, ally.Owner) || _mobs.IsDead(ally))
                continue;

            if (args.Mode == MCXenoQueenSupportMode.PlasmaScreech)
            {
                if (!_plasma.CanReceivePlasma(ally.Owner))
                    continue;

                var buff = EnsureComp<MCXenoQueenSupportBuffComponent>(ally);
                buff.PlasmaUntil = time + ScreechDuration;
                buff.NextPlasmaPulse = time + PulseInterval;
                _plasma.RegenPlasma(ally.Owner, _plasma.GetMaxPlasma(ally.Owner) / 3f);
            }
            else
            {
                var buff = EnsureComp<MCXenoQueenSupportBuffComponent>(ally);
                buff.FrenzyUntil = time + ScreechDuration;
            }
        }

        if (TryComp<MCXenoScreechComponent>(queen, out var screech))
            _audio.PlayPvs(screech.SoundEffect, queen);

        ApplyScreechLockout(queen, args.Mode);
    }

    private void OnBasicScreech(Entity<MCXenoQueenSupportComponent> queen, ref MCXenoQueenScreechedEvent args)
    {
        if (_net.IsServer)
            ApplyScreechLockout(queen, null);
    }

    private void ApplyScreechLockout(EntityUid queen, MCXenoQueenSupportMode? used)
    {
        foreach (var action in _actions.GetActions(queen))
        {
            var seconds = _actions.GetEvent(action) switch
            {
                MCXenoScreechActionEvent when used is not null => 10,
                MCXenoQueenSupportActionEvent { Mode: not MCXenoQueenSupportMode.Bulwark } support when support.Mode != used
                    => used is null ? 15 : 5,
                _ => 0,
            };

            if (seconds == 0)
                continue;

            var lockout = TimeSpan.FromSeconds(seconds);
            if (action.Comp.Cooldown is { } current && current.End >= _timing.CurTime + lockout)
                continue;

            _actions.SetCooldown(action.Owner, lockout);
        }
    }

    private void OnGivePlasma(Entity<MCXenoQueenSupportComponent> queen, ref MCXenoQueenGivePlasmaActionEvent args)
    {
        if (_net.IsClient || args.Handled || args.Target == queen.Owner ||
            !_hive.FromSameHive(queen.Owner, args.Target) || _mobs.IsDead(args.Target) ||
            Transform(queen).MapID != Transform(args.Target).MapID ||
            !_plasma.CanReceivePlasma(args.Target) || _plasma.IsFullPlasma(args.Target) ||
            !TrySpend(queen, 150))
        {
            return;
        }

        args.Handled = true;
        _plasma.RegenPlasma(args.Target, 300);
        _popup.PopupEntity(Loc.GetString("mc-xeno-queen-plasma-received"), args.Target, args.Target);
    }

    private bool ToggleBulwark(Entity<MCXenoQueenSupportComponent> queen, EntityUid action)
    {
        if (queen.Comp.BulwarkAction is not null)
        {
            EndBulwark(queen);
            return false;
        }

        if (!TrySpend(queen, 100))
            return false;

        queen.Comp.BulwarkAction = action;
        queen.Comp.BulwarkCenter = _transform.GetMapCoordinates(queen);
        queen.Comp.NextBulwarkCost = _timing.CurTime + PulseInterval;
        _actions.SetToggled(action, true);
        MarkBulwarkAllies(queen);
        return true;
    }

    private void EndBulwark(Entity<MCXenoQueenSupportComponent> queen)
    {
        if (queen.Comp.BulwarkAction is { } action && !TerminatingOrDeleted(action))
        {
            _actions.SetToggled(action, false);
            _actions.SetCooldown(action, TimeSpan.FromSeconds(20));
        }

        queen.Comp.BulwarkAction = null;
    }

    private void MarkBulwarkAllies(Entity<MCXenoQueenSupportComponent> queen)
    {
        foreach (var ally in _lookup.GetEntitiesInRange<MobStateComponent>(queen.Comp.BulwarkCenter, BulwarkRadius))
        {
            if (_hive.FromSameHive(queen.Owner, ally.Owner) && !_mobs.IsDead(ally))
                EnsureComp<MCXenoQueenSupportBuffComponent>(ally).BulwarkSource = queen.Owner;
        }
    }

    private bool IsProtected(EntityUid ally, EntityUid? source)
    {
        if (!TryComp<MCXenoQueenSupportComponent>(source, out var queen) || queen.BulwarkAction is null ||
            !_hive.FromSameHive(ally, source.Value))
        {
            return false;
        }

        var position = _transform.GetMapCoordinates(ally);
        return position.MapId == queen.BulwarkCenter.MapId &&
               (position.Position - queen.BulwarkCenter.Position).LengthSquared() <= BulwarkRadius * BulwarkRadius;
    }

    private void OnBulwarkArmor(Entity<MCXenoQueenSupportBuffComponent> ally, ref MCArmorModifyEvent args)
    {
        if (IsProtected(ally, ally.Comp.BulwarkSource) && TryComp<MCArmorComponent>(ally, out var armor))
            args.SoftArmor += armor.Soft * 0.25f;
    }

    private void OnFrenzyDamage(Entity<MCXenoQueenSupportBuffComponent> ally, ref GetMeleeDamageEvent args)
    {
        if (_timing.CurTime < ally.Comp.FrenzyUntil && args.User == ally.Owner)
            args.Damage *= 1.1f;
    }

    private bool TrySpend(EntityUid queen, int cost)
    {
        if (!_plasma.HasPlasma(queen, cost))
        {
            _popup.PopupEntity(Loc.GetString("mc-xeno-primordial-shot-no-plasma"), queen, queen);
            return false;
        }

        _plasma.RemovePlasma(queen, cost);
        return true;
    }

    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var time = _timing.CurTime;
        var queens = EntityQueryEnumerator<MCXenoQueenSupportComponent>();
        while (queens.MoveNext(out var uid, out var support))
        {
            if (support.BulwarkAction is not { } action)
                continue;

            if (TerminatingOrDeleted(action) || !_mobs.IsAlive(uid) ||
                _transform.GetMapCoordinates(uid) != support.BulwarkCenter)
            {
                EndBulwark((uid, support));
                continue;
            }

            if (time < support.NextBulwarkCost)
                continue;

            if (!_plasma.HasPlasma(uid, 100))
            {
                EndBulwark((uid, support));
                continue;
            }

            _plasma.RemovePlasma(uid, 100);
            support.NextBulwarkCost = time + PulseInterval;
            MarkBulwarkAllies((uid, support));
        }

        var buffs = EntityQueryEnumerator<MCXenoQueenSupportBuffComponent>();
        while (buffs.MoveNext(out var uid, out var buff))
        {
            if (time < buff.PlasmaUntil && time >= buff.NextPlasmaPulse)
            {
                buff.NextPlasmaPulse = time + PulseInterval;
                _plasma.RegenWeedBonus(uid, 0.5f);
            }

            if (time >= buff.FrenzyUntil && time >= buff.PlasmaUntil && !IsProtected(uid, buff.BulwarkSource))
                RemCompDeferred<MCXenoQueenSupportBuffComponent>(uid);
        }
    }
}
