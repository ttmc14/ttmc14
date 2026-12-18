using System.Numerics;
using Content.Shared.Damage;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Map;
using Robust.Shared.Physics.Events;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.King.Conqueror;

public sealed partial class MCXenoConquerorSystem
{
    public const int ComboLength = 3;
    public static readonly TimeSpan ComboWindow = TimeSpan.FromSeconds(6);
    public static readonly TimeSpan ComboWarning = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan ComboCompletedDisplay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan FinisherCooldown = TimeSpan.FromSeconds(10);

    [Dependency] private readonly MCXenoConquerorKickSystem _kick = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;
    [Dependency] private readonly SharedStunSystem _sharedStun = null!;

    private void OnWillToggle(Entity<MCXenoConquerorComponent> king, ref MCXenoConquerorWillActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (Net.IsClient)
            return;

        king.Comp.WillEnabled = !king.Comp.WillEnabled;
        king.Comp.ComboSequence = string.Empty;
        king.Comp.ComboExpiresAt = TimeSpan.Zero;
        Dirty(king);
        Actions.SetToggled(args.Action.AsNullable(), king.Comp.WillEnabled);
    }

    private void OnAttackReady(Entity<MCXenoConquerorComponent> king, ref MeleeAttackReadyEvent args)
    {
        if (Net.IsClient || args.User != king.Owner || king.Comp.Blocking || !_blocker.CanMove(king))
            return;

        var origin = _transform.GetMapCoordinates(king);
        var aim = _transform.ToMapCoordinates(args.Aim);
        if (aim.MapId != origin.MapId)
            return;

        var target = args.Target ?? FindLungeTarget(king, origin, aim);
        if (target is not { } selected || !CanComboTarget(king, selected) ||
            !_interaction.InRangeUnobstructed(king.Owner, selected, 2f))
        {
            return;
        }

        var direction = _transform.GetWorldPosition(selected) - origin.Position;
        var distance = direction.Length();
        if (distance <= 1f || distance > 2f)
            return;

        var step = new MapCoordinates(origin.Position + Vector2.Normalize(direction) * (distance - 0.9f), aim.MapId);
        if (!_construction.CanPlace(king, _transform.ToCoordinates(step), out _, needsWeeds: false))
            return;

        _transform.SetMapCoordinates(king, step);
        if (args.Heavy)
            args.AdditionalTarget = selected;
    }

    private EntityUid? FindLungeTarget(EntityUid king, MapCoordinates origin, MapCoordinates aim)
    {
        var offset = aim.Position - origin.Position;
        if (offset.LengthSquared() < 0.01f)
            return null;

        var direction = Vector2.Normalize(offset);
        var nearest = 2f;
        EntityUid? selected = null;
        foreach (var candidate in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(origin, 2f))
        {
            var delta = _transform.GetWorldPosition(candidate) - origin.Position;
            var along = Vector2.Dot(delta, direction);
            if (along <= 0f || along >= nearest || (delta - direction * along).LengthSquared() > 0.25f ||
                !CanComboTarget(king, candidate.Owner) ||
                !_interaction.InRangeUnobstructed(king, candidate.Owner, 2f))
            {
                continue;
            }

            nearest = along;
            selected = candidate.Owner;
        }

        return selected;
    }

    private bool CanComboTarget(EntityUid king, EntityUid target)
    {
        return HasComp<HumanoidAppearanceComponent>(target) && ValidateTarget(king, target);
    }

    private void OnMeleeHit(Entity<MCXenoConquerorComponent> king, ref MeleeHitEvent args)
    {
        if (Net.IsClient || !args.IsHit || args.User != king.Owner || king.Comp.Blocking)
            return;

        var time = _timing.CurTime;
        var canBuildCombo = king.Comp.WillEnabled && time >= king.Comp.NextFinisher;

        foreach (var target in args.HitEntities)
        {
            if (!CanComboTarget(king, target))
                continue;

            RaiseEffect(king, target);
            if (!canBuildCombo)
                return;

            var right = args.Direction is not null;
            var previous = time < king.Comp.ComboExpiresAt ? king.Comp.ComboSequence : string.Empty;
            king.Comp.ComboSequence = previous + (right ? 'R' : 'L');
            if (king.Comp.ComboSequence.Length < ComboLength)
            {
                king.Comp.ComboExpiresAt = time + ComboWindow;
                Dirty(king);
                return;
            }

            king.Comp.ComboExpiresAt = time + ComboCompletedDisplay;
            king.Comp.NextFinisher = time + FinisherCooldown;
            Dirty(king);

            var finish = ApplyFinisher(king, target, king.Comp.ComboSequence[^2] == 'R', right, args.BaseDamage);
            _popup.PopupEntity(Loc.GetString(finish), king, king);
            return;
        }
    }

    private LocId ApplyFinisher(EntityUid king, EntityUid target, bool previousRight, bool right, DamageSpecifier damage)
    {
        switch (previousRight, right)
        {
            case (false, false):
                _damage.TryChangeDamage(target, damage * 0.2f, origin: king, tool: king, armorPiercing: 100);
                return "mc-conqueror-jab";
            case (false, true):
                DisplaceThenKnockDown(king, target, 1.05, 0.45);
                return "mc-conqueror-punch";
            case (true, false):
                DisplaceThenKnockDown(king, target, 1.2, 0.3, airborne: true);
                return "mc-conqueror-uppercut";
            default:
                _kick.Kick(king, target, damage);
                return "mc-conqueror-kick";
        }
    }

    private void OnAirborneCollide(Entity<MCXenoConquerorAirborneComponent> victim, ref PreventCollideEvent args)
    {
        if (HasComp<MobStateComponent>(args.OtherEntity))
            args.Cancelled = true;
    }

    private void DisplaceThenKnockDown(EntityUid king, EntityUid target, double immobilize, double knockdown,
        bool airborne = false)
    {
        var delay = TimeSpan.FromSeconds(immobilize);
        if (airborne)
        {
            var flight = EnsureComp<MCXenoConquerorAirborneComponent>(target);
            flight.LandAt = _timing.CurTime + delay;
        }

        _knockback.KnockbackFrom(target, king, 1f, 5f);
        _sharedStun.TrySlowdown(target, delay, true, 0f, 0f);
        if (airborne)
            return;

        Timer.Spawn(delay, () =>
        {
            if (!TerminatingOrDeleted(target) && !IsDead(target))
                _sharedStun.TryKnockdown(target, TimeSpan.FromSeconds(knockdown), true);
        });
    }

    private void UpdateAirborne()
    {
        var query = EntityQueryEnumerator<MCXenoConquerorAirborneComponent>();
        while (query.MoveNext(out var uid, out var flight))
        {
            if (_timing.CurTime < flight.LandAt)
                continue;

            RemCompDeferred<MCXenoConquerorAirborneComponent>(uid);
            if (!IsDead(uid))
                _sharedStun.TryKnockdown(uid, TimeSpan.FromSeconds(0.3), true);
        }
    }

    private void ResetCombo(Entity<MCXenoConquerorComponent> king)
    {
        if (king.Comp.ComboSequence.Length == 0)
            return;

        king.Comp.ComboSequence = string.Empty;
        king.Comp.ComboExpiresAt = TimeSpan.Zero;
        Dirty(king);
    }

    private void UpdateCombos()
    {
        var time = _timing.CurTime;
        var query = EntityQueryEnumerator<MCXenoConquerorComponent>();
        while (query.MoveNext(out var king, out var conqueror))
        {
            if (time >= conqueror.ComboExpiresAt)
                ResetCombo((king, conqueror));
        }
    }
}
