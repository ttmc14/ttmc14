using Content.Shared._MC.Knockback;
using Content.Shared._MC.Mob.Stamina;
using Content.Shared._MC.StatusEffects.Stagger;
using Content.Shared._MC.StatusEffects.Stun;
using Content.Shared.Damage;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Movement.Systems;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Physics.Events;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.Praetorian.Dancer;

public sealed partial class MCXenoDancerSystem : MCXenoAbilitySystem
{
    [Dependency] private readonly DamageableSystem _damage = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly MCKnockbackSystem _knockback = null!;
    [Dependency] private readonly MCStunSystem _stun = null!;
    [Dependency] private readonly MCStaminaSystem _stamina = null!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCXenoDancerComponent, MCXenoDancerDodgeActionEvent>(OnDodge);
        SubscribeLocalEvent<MCXenoDancerComponent, MCXenoDancerImpaleActionEvent>(OnImpale);
        SubscribeLocalEvent<MCXenoDancerComponent, MCXenoDancerTailTripActionEvent>(OnTailTrip);
        SubscribeLocalEvent<MCXenoDancerComponent, MCXenoDancerTailHookActionEvent>(OnTailHook);
        SubscribeLocalEvent<MCXenoDancerComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<MCXenoDancerComponent, MCXenoDancerBatonPassActionEvent>(OnBatonPass);
        SubscribeLocalEvent<MCXenoBatonPassComponent, RefreshMovementSpeedModifiersEvent>(OnBatonPassSpeed);
        SubscribeLocalEvent<MCXenoBatonPassComponent, ComponentRemove>(OnBatonPassRemove);
        SubscribeLocalEvent<MCXenoDancerDodgeComponent, ComponentStartup>(OnDodgeStartup);
        SubscribeLocalEvent<MCXenoDancerDodgeComponent, ComponentRemove>(OnDodgeRemove);
        SubscribeLocalEvent<MCXenoDancerDodgeComponent, RefreshMovementSpeedModifiersEvent>(OnDodgeSpeed);
        SubscribeLocalEvent<MCXenoDancerDodgeComponent, PreventCollideEvent>(OnDodgeCollision);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (Net.IsClient)
            return;

        UpdateBatonPass();
        var dodgers = EntityQueryEnumerator<MCXenoDancerDodgeComponent>();
        while (dodgers.MoveNext(out var dancer, out var dodge))
        {
            if (_timing.CurTime >= dodge.ExpiresAt || IsDead(dancer))
                RemCompDeferred<MCXenoDancerDodgeComponent>(dancer);
        }

        var marked = EntityQueryEnumerator<MCXenoDancerMarkComponent>();
        while (marked.MoveNext(out var target, out var mark))
        {
            if (_timing.CurTime >= mark.ExpiresAt)
                RemCompDeferred<MCXenoDancerMarkComponent>(target);
        }
    }

    private void OnDodge(Entity<MCXenoDancerComponent> dancer, ref MCXenoDancerDodgeActionEvent args)
    {
        if (args.Handled || !TryUseAction(dancer, args.Action))
            return;

        args.Handled = true;

        if (Net.IsClient)
            return;

        var dodge = EnsureComp<MCXenoDancerDodgeComponent>(dancer);
        dodge.ExpiresAt = _timing.CurTime + TimeSpan.FromSeconds(8);
        dodge.Struck.Clear();
    }

    private void OnDodgeStartup(Entity<MCXenoDancerDodgeComponent> dancer, ref ComponentStartup args)
    {
        _movement.RefreshMovementSpeedModifiers(dancer);
    }

    private void OnDodgeRemove(Entity<MCXenoDancerDodgeComponent> dancer, ref ComponentRemove args)
    {
        _movement.RefreshMovementSpeedModifiers(dancer);
    }

    private void OnDodgeSpeed(
        Entity<MCXenoDancerDodgeComponent> dancer,
        ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(1.3f, 1.3f);
    }

    private void OnDodgeCollision(Entity<MCXenoDancerDodgeComponent> dancer, ref PreventCollideEvent args)
    {
        var target = args.OtherEntity;
        if (!IsMob(target))
            return;

        args.Cancelled = true;
        if (Net.IsClient || !ValidateTarget(dancer, target) || !dancer.Comp.Struck.Add(target))
            return;

        Hit(dancer, target, 1f);
        Mark(target);
    }

    private void OnMeleeHit(Entity<MCXenoDancerComponent> dancer, ref MeleeHitEvent args)
    {
        if (Net.IsClient)
            return;

        foreach (var target in args.HitEntities)
        {
            if (ValidateTarget(dancer, target))
                Mark(target);
        }
    }

    private void Mark(EntityUid target)
    {
        EnsureComp<MCXenoDancerMarkComponent>(target).ExpiresAt = _timing.CurTime + TimeSpan.FromSeconds(4);
    }

    private bool IsMarked(EntityUid target)
    {
        return TryComp<MCXenoDancerMarkComponent>(target, out var mark) && _timing.CurTime < mark.ExpiresAt;
    }

    private void OnTailTrip(Entity<MCXenoDancerComponent> dancer, ref MCXenoDancerTailTripActionEvent args)
    {
        if (args.Handled || !TryUseAction(dancer, args.Action))
            return;

        args.Handled = true;

        if (Net.IsClient)
            return;

        var staminaDamage = GetDamage(dancer).GetTotal().Float();
        foreach (var target in GetTailTargets(dancer, 1.5f))
        {
            var marked = IsMarked(target);
            _stun.Paralyze(target, TimeSpan.FromSeconds(marked ? 1.5 : 0.5));
            _stun.Stagger(target, TimeSpan.FromSeconds(marked ? 3 : 1.5));
            _stamina.ApplyDamage(target, staminaDamage);
        }
    }

    private void OnTailHook(Entity<MCXenoDancerComponent> dancer, ref MCXenoDancerTailHookActionEvent args)
    {
        if (args.Handled || !TryUseAction(dancer, args.Action))
            return;

        args.Handled = true;

        if (Net.IsClient)
            return;

        foreach (var target in GetTailTargets(dancer, 2f))
        {
            var marked = IsMarked(target);
            Hit(dancer, target, 0.5f);
            _knockback.KnockbackFrom(target, dancer, -1f, 5f);
            _stun.Slowdown(target, TimeSpan.FromSeconds(marked ? 3 : 1));

            if (marked)
                _stun.Paralyze(target, TimeSpan.FromSeconds(0.1));
        }
    }

    private IEnumerable<EntityUid> GetTailTargets(EntityUid dancer, float range)
    {
        foreach (var target in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(
                     Transform(dancer).Coordinates, range))
        {
            if (ValidateTarget(dancer, target.Owner) && _interaction.InRangeUnobstructed(dancer, target.Owner, range))
                yield return target.Owner;
        }
    }

    private void OnImpale(Entity<MCXenoDancerComponent> dancer, ref MCXenoDancerImpaleActionEvent args)
    {
        var target = args.Target;
        var humanoid = HasComp<HumanoidAppearanceComponent>(target);
        if (args.Handled || !IsDamageable(target) ||
            !TryUseAction(dancer, args.Action, target, affectOnStructures: true))
        {
            return;
        }

        args.Handled = true;

        if (Net.IsClient)
            return;

        if (!humanoid)
        {
            Hit(dancer, target, 1.5f);
            return;
        }

        var multiplier = 1.2f;
        if (HasComp<MCStaggerComponent>(target))
            multiplier += 0.25f;

        if (HasComp<SlowedDownComponent>(target))
            multiplier += 0.25f;

        if (_stun.IsParalyzed(target))
            multiplier += 0.5f;

        Hit(dancer, target, multiplier, IsMarked(target) ? 20 : 0);
        if (multiplier > 1.7f)
            _knockback.KnockbackFrom(target, dancer, 1f, 5f);
    }

    private void Hit(EntityUid dancer, EntityUid target, float multiplier, int armorPiercing = 0)
    {
        _damage.TryChangeDamage(target, GetDamage(dancer) * multiplier, origin: dancer, tool: dancer,
            armorPiercing: armorPiercing);
        RaiseEffect(dancer, target);
    }
}
