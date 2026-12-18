using System.Numerics;
using Content.Shared._MC.Knockback;
using Content.Shared._MC.StatusEffects.Stun;
using Content.Shared.Damage;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Robust.Shared.Map;

namespace Content.Shared._MC.Xeno.Abilities.Praetorian.Oppressor;

public sealed class MCXenoOppressorSystem : MCXenoAbilitySystem
{
    [Dependency] private readonly DamageableSystem _damage = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly MCKnockbackSystem _knockback = null!;
    [Dependency] private readonly MCStunSystem _stun = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCXenoOppressorComponent, MCXenoOppressorAbductActionEvent>(OnAbduct);
        SubscribeLocalEvent<MCXenoOppressorComponent, MCXenoOppressorDislocateActionEvent>(OnDislocate);
        SubscribeLocalEvent<MCXenoOppressorComponent, MCXenoOppressorTailLashActionEvent>(OnTailLash);
    }

    private void OnAbduct(Entity<MCXenoOppressorComponent> oppressor, ref MCXenoOppressorAbductActionEvent args)
    {
        const float range = 6f;
        if (args.Handled || !TryGetAim(oppressor, args.Target, out var origin, out var direction) ||
            !TryUseAction(oppressor, args.Action))
        {
            return;
        }

        args.Handled = true;

        if (Net.IsClient)
            return;

        foreach (var target in GetTargets(oppressor, range))
        {
            var offset = _transform.GetWorldPosition(target) - origin;
            var distance = Vector2.Dot(offset, direction);
            if (distance <= 0f || (offset - direction * distance).LengthSquared() > 0.25f)
                continue;

            var pull = MathF.Max(0f, offset.Length() - 0.75f);
            if (pull > 0f)
                _knockback.Knockback(target, -offset, pull, 9f);

            _stun.Slowdown(target, TimeSpan.FromSeconds(2));
            RaiseEffect(oppressor, target);
        }
    }

    private void OnDislocate(
        Entity<MCXenoOppressorComponent> oppressor,
        ref MCXenoOppressorDislocateActionEvent args)
    {
        if (args.Handled || !HasComp<HumanoidAppearanceComponent>(args.Target) ||
            !TryUseAction(oppressor, args.Action, args.Target))
        {
            return;
        }

        args.Handled = true;

        if (Net.IsClient)
            return;

        _damage.TryChangeDamage(args.Target, oppressor.Comp.DislocateDamage, origin: oppressor, tool: oppressor);
        _knockback.KnockbackFrom(args.Target, oppressor, 3f, 7f);
        _stun.Paralyze(args.Target, TimeSpan.FromSeconds(1));
        RaiseEffect(oppressor, args.Target);
    }

    private void OnTailLash(Entity<MCXenoOppressorComponent> oppressor, ref MCXenoOppressorTailLashActionEvent args)
    {
        if (args.Handled || !TryGetAim(oppressor, args.Target, out var origin, out var direction) ||
            !TryUseAction(oppressor, args.Action))
        {
            return;
        }

        args.Handled = true;

        if (Net.IsClient)
            return;

        foreach (var target in GetTargets(oppressor, 2f))
        {
            var offset = _transform.GetWorldPosition(target) - origin;
            if (Vector2.Dot(direction, offset) < offset.Length() * 0.5f)
                continue;

            _knockback.KnockbackFrom(target, oppressor, 2.5f, 7f);
            _stun.Paralyze(target, TimeSpan.FromSeconds(0.5));
        }
    }

    private bool TryGetAim(EntityUid oppressor, EntityCoordinates target, out Vector2 origin, out Vector2 direction)
    {
        var from = _transform.GetMapCoordinates(oppressor);
        var to = _transform.ToMapCoordinates(target);
        origin = from.Position;
        direction = default;

        if (from.MapId != to.MapId || from.Position == to.Position)
            return false;

        direction = Vector2.Normalize(to.Position - from.Position);
        return true;
    }

    private IEnumerable<EntityUid> GetTargets(EntityUid oppressor, float range)
    {
        foreach (var target in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(
                     Transform(oppressor).Coordinates, range))
        {
            if (ValidateTarget(oppressor, target.Owner) &&
                _interaction.InRangeUnobstructed(oppressor, target.Owner, range))
            {
                yield return target.Owner;
            }
        }
    }
}
