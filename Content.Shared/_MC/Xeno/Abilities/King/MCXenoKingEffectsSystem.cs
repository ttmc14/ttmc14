using Content.Shared._MC.StatusEffects.Stun;
using Content.Shared._MC.Weapon.Range;
using Content.Shared.ActionBlocker;
using Content.Shared.Damage;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Events;
using Content.Shared.Movement.Events;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.King;

/// <summary>
/// Applies and clears the control effects of the King's psychic attacks.
/// </summary>
public sealed class MCXenoKingEffectsSystem : EntitySystem
{
    [Dependency] private readonly ActionBlockerSystem _blockers = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCStunSystem _stun = null!;
    [Dependency] private readonly SharedGunSystem _guns = null!;
    [Dependency] private readonly SharedHandsSystem _hands = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoKingPetrifiedComponent, UpdateCanMoveEvent>(OnPetrifiedMove);
        SubscribeLocalEvent<MCXenoKingPetrifiedComponent, AttackAttemptEvent>(OnPetrifiedAttack);
        SubscribeLocalEvent<MCXenoKingPetrifiedComponent, BeforeDamageChangedEvent>(OnPetrifiedDamage);
        SubscribeLocalEvent<MCXenoKingPetrifiedComponent, ComponentShutdown>(OnPetrificationEnded);
        SubscribeLocalEvent<MCXenoKingOffGuardedComponent, MCGunUserSpreadEvent>(OnOffGuardSpread);
    }

    /// <summary>
    /// Freezes a victim and protects it from damage for the duration of Petrify.
    /// </summary>
    public void Petrify(EntityUid victim)
    {
        var stone = EnsureComp<MCXenoKingPetrifiedComponent>(victim);
        stone.ExpiresAt = _timing.CurTime + TimeSpan.FromSeconds(6);
        _blockers.UpdateCanMove(victim);
    }

    /// <summary>
    /// Briefly disrupts the victim and increases the spread of its weapons.
    /// </summary>
    public void OffGuard(EntityUid victim)
    {
        var effect = EnsureComp<MCXenoKingOffGuardedComponent>(victim);
        effect.ExpiresAt = _timing.CurTime + TimeSpan.FromSeconds(10);
        _stun.Stagger(victim, TimeSpan.FromSeconds(4));
        RefreshHeldGuns(victim);
    }

    private static void OnPetrifiedMove(Entity<MCXenoKingPetrifiedComponent> victim, ref UpdateCanMoveEvent args)
    {
        if (victim.Comp.Running)
            args.Cancel();
    }

    private static void OnPetrifiedAttack(Entity<MCXenoKingPetrifiedComponent> victim, ref AttackAttemptEvent args)
    {
        args.Cancel();
    }

    private static void OnPetrifiedDamage(Entity<MCXenoKingPetrifiedComponent> victim, ref BeforeDamageChangedEvent args)
    {
        if (args.Damage.GetTotal() > 0)
            args.Cancelled = true;
    }

    private void OnPetrificationEnded(Entity<MCXenoKingPetrifiedComponent> victim, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(victim))
            _blockers.UpdateCanMove(victim);
    }

    private static void OnOffGuardSpread(Entity<MCXenoKingOffGuardedComponent> victim, ref MCGunUserSpreadEvent args)
    {
        args.MinAngle += Angle.FromDegrees(8);
        args.MaxAngle += Angle.FromDegrees(14);
    }

    private void RefreshHeldGuns(EntityUid victim)
    {
        foreach (var item in _hands.EnumerateHeld(victim))
        {
            if (TryComp<GunComponent>(item, out var gun))
                _guns.RefreshModifiers((item, gun));
        }
    }

    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var stones = EntityQueryEnumerator<MCXenoKingPetrifiedComponent>();
        while (stones.MoveNext(out var uid, out var stone))
        {
            if (_timing.CurTime >= stone.ExpiresAt)
                RemComp<MCXenoKingPetrifiedComponent>(uid);
        }

        var offGuard = EntityQueryEnumerator<MCXenoKingOffGuardedComponent>();
        while (offGuard.MoveNext(out var uid, out var effect))
        {
            if (_timing.CurTime < effect.ExpiresAt)
                continue;

            RemComp<MCXenoKingOffGuardedComponent>(uid);
            RefreshHeldGuns(uid);
        }
    }
}
