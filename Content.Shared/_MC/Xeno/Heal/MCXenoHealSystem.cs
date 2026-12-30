using Content.Shared._MC.Damage;
using Content.Shared._MC.Xeno.Hive.Systems;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._RMC14.Atmos;
using Content.Shared._RMC14.Damage;
using Content.Shared._RMC14.Xenonids.Pheromones;
using Content.Shared._RMC14.Xenonids.Rest;
using Content.Shared._RMC14.Xenonids.Weeds;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Heal;

public sealed class MCXenoHealSystem : MCEntitySystemSingleton<MCXenoHealSingletonComponent>
{
    private const float XenoRestingHeal = 1;
    private const float UpdateFrequency = 1;

    private static readonly ProtoId<DamageGroupPrototype> BruteGroup = "MCBrute";
    private static readonly ProtoId<DamageGroupPrototype> BurnGroup = "MCBurn";
    private static readonly ProtoId<DamageGroupPrototype> ToxinGroup = "MCToxin";

    [Dependency] private readonly IGameTiming _timing = null!;

    [Dependency] private readonly MobThresholdSystem _mobThresholds = null!;
    [Dependency] private readonly DamageableSystem _damageable = null!;

    [Dependency] private readonly SharedRMCDamageableSystem _rmcDamageable = null!;
    [Dependency] private readonly SharedRMCFlammableSystem _rmcFlammable = null!;

    [Dependency] private readonly MCSharedXenoHiveSystem _mcXenoHive = null!;

    private EntityQuery<DamageableComponent> _damageableQuery;
    private EntityQuery<AffectableByWeedsComponent> _rmcAffectableQuery;
    private EntityQuery<XenoRecoveryPheromonesComponent> _rmcXenoRecoveryPheromonesQuery;
    private EntityQuery<Constructions.Weeds.MCXenoWeedsRegenerationComponent> _mcWeedsRegenerationQuery;
    private EntityQuery<MCXenoHealCacheComponent> _mcXenoHealthCacheQuery;

    public override void Initialize()
    {
        base.Initialize();

        _damageableQuery = GetEntityQuery<DamageableComponent>();
        _rmcAffectableQuery = GetEntityQuery<AffectableByWeedsComponent>();
        _rmcXenoRecoveryPheromonesQuery = GetEntityQuery<XenoRecoveryPheromonesComponent>();
        _mcWeedsRegenerationQuery = GetEntityQuery<Constructions.Weeds.MCXenoWeedsRegenerationComponent>();
        _mcXenoHealthCacheQuery = GetEntityQuery<MCXenoHealCacheComponent>();

        SubscribeLocalEvent<MCXenoHealComponent, DamageChangedEvent>(OnHealDamageChanged);
        SubscribeLocalEvent<XenoRecoveryPheromonesComponent, ComponentStartup>(OnRecoverPheromonesStartup);
    }

    private void OnRecoverPheromonesStartup(Entity<XenoRecoveryPheromonesComponent> entity, ref ComponentStartup args)
    {
        if (!TryComp<MCXenoHealComponent>(entity, out var xenoHealComponent))
            return;

        xenoHealComponent.RegenerationTimeNext = _timing.CurTime + TimeSpan.FromSeconds(UpdateFrequency);
        DirtyField(entity, xenoHealComponent, nameof(MCXenoHealComponent.RegenerationTimeNext));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<MCXenoHealComponent>();
        while (query.MoveNext(out var uid, out var xenoHealComponent))
        {
            if (_timing.CurTime < xenoHealComponent.RegenerationTimeNext)
                continue;

            xenoHealComponent.RegenerationTimeNext = _timing.CurTime + TimeSpan.FromSeconds(UpdateFrequency);

            if (_rmcFlammable.IsOnFire(uid))
                continue;

            var affectable = _rmcAffectableQuery.CompOrNull(uid);
            if (!affectable?.OnXenoWeeds ?? false)
                continue;

            var resting = HasComp<XenoRestingComponent>(uid);
            var multiplier = resting ? xenoHealComponent.RestingMultiplier : xenoHealComponent.StandMultiplier;

            multiplier *= GetWeedsHealthMultiplier(uid);
            multiplier *= GetRulerHealthMultiplier(uid);

            HealWounds((uid, xenoHealComponent), multiplier, powerScaling: true);
        }
    }

    private void OnHealDamageChanged(Entity<MCXenoHealComponent> entity, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased)
            return;

        entity.Comp.RegenerationPower = 0;
        DirtyField(entity, entity.Comp, nameof(MCXenoHealComponent.RegenerationPower));

        if (GetRecoveryAura(entity) > 0)
            return;

        entity.Comp.RegenerationTimeNext = _timing.CurTime + entity.Comp.RegenerationDelay;
        DirtyField(entity, entity.Comp, nameof(MCXenoHealComponent.RegenerationTimeNext));
    }

    /// <summary>
    /// Heals wounds and optionally advances the target's regeneration ramp.
    /// </summary>
    public float HealWounds(
        Entity<MCXenoHealComponent?> entity,
        float multiplier = XenoRestingHeal,
        bool powerScaling = false,
        float baseHeal = 1,
        float maxHealthMultiplier = 0.0375f)
    {
        if (!Resolve(entity, ref entity.Comp))
            return 0;

        var recoveryAura = GetRecoveryAura(entity);
        var maxHealth = GetMaxHealth(entity);

        // 1 damage + 3.75% max health, with scaling power.
        // +1% max health per recovery level, up to +5%
        var amount = baseHeal + maxHealth * maxHealthMultiplier + recoveryAura * maxHealth * 0.01f;

        if (powerScaling)
        {
            var rampMultiplier = recoveryAura > 0 ? 30f : 20f;
            var increment = entity.Comp.RegenerationRampAmount * rampMultiplier;
            var power = float.Min(entity.Comp.RegenerationPower + increment, 1);
            amount *= power;

            if (entity.Comp.RegenerationPower != power)
            {
                entity.Comp.RegenerationPower = power;
                DirtyField(entity, entity.Comp, nameof(MCXenoHealComponent.RegenerationPower));
            }
        }

        amount *= multiplier * Inst.Comp.GlobalHealBuff;
        if (powerScaling)
        {
            HealPassive(entity, amount);
            return amount;
        }

        Heal(entity, amount);

        return amount;
    }

    /// <summary>
    /// Applies active healing and reports the actual health restored to interested abilities.
    /// </summary>
    public void Heal(EntityUid uid, float amount) => Heal(uid, amount, burnFirst: false);

    /// <summary>
    /// Applies active healing in the specified wound order and reports the actual health restored.
    /// </summary>
    public void Heal(EntityUid uid, float amount, bool burnFirst)
    {
        var delta = ApplyHeal(uid, amount, burnFirst);
        if (delta is null || delta.GetTotal() >= 0)
            return;

        var brute = -delta.DamageDict.GetValueOrDefault(MCDamageableSystem.DamageBruteId.Id).Float();
        var burn = -delta.DamageDict.GetValueOrDefault(MCDamageableSystem.DamageBurnId.Id).Float();
        var ev = new MCXenoHealedEvent(brute, burn);
        RaiseLocalEvent(uid, ref ev);
    }

    /// <summary>
    /// Restores wounds without triggering another shared heal.
    /// </summary>
    /// <returns>Health actually restored after clamping to remaining wounds.</returns>
    public float HealPassive(EntityUid uid, float amount) =>
        -(ApplyHeal(uid, amount, burnFirst: false)?.GetTotal().Float() ?? 0f);

    private DamageSpecifier? ApplyHeal(EntityUid uid, float amount, bool burnFirst)
    {
        if (amount <= 0f)
            return null;

        var first = burnFirst ? BurnGroup : BruteGroup;
        var second = burnFirst ? BruteGroup : BurnGroup;
        var damage = _rmcDamageable.DistributeDamageCached(uid, first, amount);
        var leftover = amount - damage.GetTotal();
        if (leftover > FixedPoint2.Zero)
        {
            damage = _rmcDamageable.DistributeDamageCached(uid, second, leftover, damage);
        }

        return _damageable.TryChangeDamage(uid, -damage, ignoreResistances: true);
    }

    public bool CheckHealthThreshold(EntityUid uid, float threshold)
    {
        return GetHealth(uid) <= GetHealthAlive(uid) * threshold;
    }

    public float GetHealth(EntityUid uid)
    {
        return _damageableQuery.TryComp(uid, out var damageableComponent)
            ? GetHealthAlive(uid) - damageableComponent.TotalDamage.Float()
            : 0;
    }

    public float GetRecoveryAura(EntityUid uid)
    {
        return _rmcXenoRecoveryPheromonesQuery.CompOrNull(uid)?.Multiplier.Float() ?? 0;
    }

    public float GetHealthAlive(EntityUid uid)
    {
        return _mcXenoHealthCacheQuery.TryGetComponent(uid, out var mcXenoHealthCacheComponent)
            ? mcXenoHealthCacheComponent.Health
            : HealCache(uid).Health;
    }

    public float GetMaxHealth(EntityUid uid)
    {
        return _mcXenoHealthCacheQuery.TryGetComponent(uid, out var mcXenoHealthCacheComponent)
            ? mcXenoHealthCacheComponent.MaxHealth
            : HealCache(uid).MaxHealth;
    }

    private MCXenoHealCacheComponent HealCache(EntityUid uid)
    {
        var healCacheComponent = EnsureComp<MCXenoHealCacheComponent>(uid);
        healCacheComponent.Health = GetHealthThreshold(uid);
        healCacheComponent.MaxHealth = GetMaxHealthThreshold(uid);
        Dirty(uid, healCacheComponent);
        return healCacheComponent;
    }

    private float GetHealthThreshold(EntityUid uid)
    {
        if (_mobThresholds.TryGetThresholdForState(uid, MobState.Critical, out var criticalThreshold))
            return criticalThreshold.Value.Float();

        return 0;
    }

    private float GetMaxHealthThreshold(EntityUid uid)
    {
        if (_mobThresholds.TryGetThresholdForState(uid, MobState.Dead, out var deadThreshold))
            return deadThreshold.Value.Float();

        if (_mobThresholds.TryGetThresholdForState(uid, MobState.Critical, out var criticalThreshold))
            return criticalThreshold.Value.Float();

        return 0;
    }

    private float GetRulerHealthMultiplier(EntityUid uid)
    {
        return _mcXenoHive.MemberHasRuler(uid) ? 1 : 0.5f;
    }

    private float GetWeedsHealthMultiplier(Entity<AffectableByWeedsComponent?> entity)
    {
        return GetWeedsRegenerationComponent(entity)?.HealthModifier ?? 1f;
    }

    private Constructions.Weeds.MCXenoWeedsRegenerationComponent? GetWeedsRegenerationComponent(Entity<AffectableByWeedsComponent?> entity)
    {
        entity.Comp ??= _rmcAffectableQuery.CompOrNull(entity);
        return entity.Comp?.LastWeedsEntity is null
            ? null
            : _mcWeedsRegenerationQuery.CompOrNull(entity.Comp.LastWeedsEntity.Value);
    }

    public float GetHealthStateRatio(EntityUid uid)
    {
        if (!_damageableQuery.TryComp(uid, out var damageable))
            return 0f;

        var currentDamage = damageable.TotalDamage.Float();
        var criticalDamageThreshold = GetHealthThreshold(uid);
        var deadDamageThreshold = GetMaxHealthThreshold(uid);

        if (criticalDamageThreshold <= 0f)
        {
            criticalDamageThreshold = deadDamageThreshold * 0.75f;
        }

        if (deadDamageThreshold <= criticalDamageThreshold)
        {
            deadDamageThreshold = criticalDamageThreshold + 100f;
        }

        if (currentDamage <= criticalDamageThreshold)
            return float.Clamp(1f - currentDamage / criticalDamageThreshold, 0f, 1f);

        if (currentDamage >= deadDamageThreshold)
            return -1f;

        return Math.Clamp(-(currentDamage - criticalDamageThreshold) / (deadDamageThreshold - criticalDamageThreshold), -1f, 0f);
    }
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MCXenoHealSingletonComponent : Component
{
    [DataField, AutoNetworkedField]
    public float GlobalHealBuff = 1;
}
