using Content.Shared._MC.Knockback;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared.Damage;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Robust.Shared.Network;

namespace Content.Shared._MC.Xeno.Abilities.King.Conqueror;

public sealed class MCXenoConquerorKickSystem : EntitySystem
{
    [Dependency] private readonly DamageableSystem _damage = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly MCKnockbackSystem _knockback = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;
    [Dependency] private readonly SharedStunSystem _stun = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoConquerorKickedComponent, ThrowDoHitEvent>(OnImpact);
        SubscribeLocalEvent<MCXenoConquerorKickedComponent, LandEvent>(OnLand);
        SubscribeLocalEvent<MCXenoConquerorKickedComponent, StopThrowEvent>(OnStop);
    }

    /// <summary>
    /// Throws the victim of a Conqueror kick and applies the bonus to the first mob hit.
    /// </summary>
    public void Kick(EntityUid source, EntityUid victim, DamageSpecifier damage)
    {
        var kicked = EnsureComp<MCXenoConquerorKickedComponent>(victim);
        kicked.Source = source;
        kicked.Damage = damage;
        kicked.Impacted = false;
        _knockback.KnockbackFrom(victim, source, 2f, 8f);

        if (!HasComp<ThrownItemComponent>(victim))
        {
            _stun.TryKnockdown(victim, TimeSpan.FromSeconds(1.5), true);
            RemCompDeferred<MCXenoConquerorKickedComponent>(victim);
        }
    }

    private void OnImpact(Entity<MCXenoConquerorKickedComponent> victim, ref ThrowDoHitEvent args)
    {
        if (_net.IsClient || victim.Comp.Impacted || !HasComp<MobStateComponent>(args.Target) ||
            _mobs.IsDead(args.Target) || TerminatingOrDeleted(victim.Comp.Source) ||
            _hive.FromSameHive(victim.Comp.Source, args.Target))
        {
            return;
        }

        victim.Comp.Impacted = true;
        _damage.TryChangeDamage(args.Target, victim.Comp.Damage, origin: victim.Comp.Source, armorPiercing: 15);
        _stun.TryKnockdown(args.Target, TimeSpan.FromSeconds(3), true);
        _knockback.KnockbackFrom(args.Target, victim, 1f, 5f);
    }

    private void OnLand(Entity<MCXenoConquerorKickedComponent> victim, ref LandEvent args)
    {
        if (_net.IsServer)
            _stun.TryKnockdown(victim, TimeSpan.FromSeconds(1.5), true);
    }

    private void OnStop(Entity<MCXenoConquerorKickedComponent> victim, ref StopThrowEvent args)
    {
        if (_net.IsServer)
            RemCompDeferred<MCXenoConquerorKickedComponent>(victim);
    }
}
