using System.Linq;
using System.Numerics;
using Content.Shared._MC.Mob.Stamina;
using Content.Shared._MC.StatusEffects.SlowdownStacks;
using Content.Shared._MC.StatusEffects.Stun;
using Content.Shared._MC.Vehicle.Operated.Components;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.King;

public sealed partial class MCXenoKingSystem
{
    private static readonly EntProtoId PsychicPulse = "MCEffectWraithWarp";
    private static readonly EntProtoId BeamSegment = "MCXenoKingBeamSegment";
    private static readonly DamageSpecifier BeamBurn = new() { DamageDict = { ["MCBurn"] = 15 } };
    private static readonly float RoarMinDot = MathF.Cos(MathF.PI / 6f);

    [Dependency] private readonly DamageableSystem _damage = null!;
    [Dependency] private readonly MCSlowdownStacksSystem _slowdown = null!;
    [Dependency] private readonly MCStaminaSystem _stamina = null!;
    [Dependency] private readonly MCStunSystem _stun = null!;

    private bool Petrify(EntityUid king)
    {
        var origin = _transform.GetMapCoordinates(king);
        var victims = new List<EntityUid>();
        foreach (var human in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(origin, 7f))
        {
            if (IsEnemyHuman(king, human.Owner) && _interaction.InRangeUnobstructed(king, human.Owner, 7f))
                victims.Add(human.Owner);
        }

        if (victims.Count == 0 || !TrySpend(king, 100))
            return false;

        Spawn(PsychicPulse, origin);
        foreach (var victim in victims)
            _effects.Petrify(victim);

        return true;
    }

    private void ShatteringRoar(EntityUid king, Vector2 direction)
    {
        const int range = 10;
        var origin = _transform.GetMapCoordinates(king);
        var hit = new HashSet<EntityUid>();
        Spawn(PsychicPulse, origin);

        for (var step = 1; step <= range; step++)
        {
            var distance = step;
            Timer.Spawn(TimeSpan.FromSeconds((distance - 1) * 0.2), () =>
            {
                if (TerminatingOrDeleted(king))
                    return;

                var severity = 1f - 0.7f * distance / range;
                Spawn(PsychicPulse, new MapCoordinates(origin.Position + direction * distance, origin.MapId));

                foreach (var victim in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(origin, distance))
                {
                    if (!IsEnemyHuman(king, victim.Owner) || hit.Contains(victim.Owner) ||
                        !CanRoarHit(king, origin, direction, victim.Owner, distance))
                    {
                        continue;
                    }

                    hit.Add(victim.Owner);
                    var damage = new DamageSpecifier { DamageDict = { ["MCBrute"] = FixedPoint2.New(40 * severity) } };
                    _damage.TryChangeDamage(victim.Owner, damage, origin: king);
                    _stamina.ApplyDamage(victim.Owner, 40 * severity);
                    _stun.Paralyze(victim.Owner, TimeSpan.FromSeconds(1));
                    _stun.Stagger(victim.Owner, TimeSpan.FromSeconds(6 * severity));
                    _slowdown.AdjustSlowdown(victim.Owner, 6 * severity);
                }

                foreach (var vehicle in _lookup.GetEntitiesInRange<MCVehicleOperatedComponent>(origin, distance))
                {
                    if (hit.Contains(vehicle.Owner) || !CanRoarHit(king, origin, direction, vehicle.Owner, distance))
                        continue;

                    hit.Add(vehicle.Owner);
                    var damage = new DamageSpecifier { DamageDict = { ["MCBrute"] = FixedPoint2.New(200 * severity) } };
                    _damage.TryChangeDamage(vehicle.Owner, damage, origin: king);
                }
            });
        }
    }

    private bool CanRoarHit(EntityUid king, MapCoordinates origin, Vector2 direction, EntityUid target, int distance)
    {
        var position = _transform.GetMapCoordinates(target);
        var offset = position.Position - origin.Position;
        return position.MapId == origin.MapId && offset.LengthSquared() <= distance * distance &&
               (offset.LengthSquared() < 0.01f || Vector2.Dot(Vector2.Normalize(offset), direction) >= RoarMinDot) &&
               _interaction.InRangeUnobstructed(origin, target, distance, predicate: uid => uid == king);
    }

    private void FireBeam(Entity<MCXenoKingComponent> king)
    {
        const float range = 10f;
        var origin = king.Comp.BeamOrigin;
        var direction = king.Comp.BeamHeading.ToWorldVec();

        for (var distance = 1; distance <= range; distance++)
            Spawn(BeamSegment, new MapCoordinates(origin.Position + direction * distance, origin.MapId));

        foreach (var human in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(origin, range + 0.5f))
        {
            if (IsEnemyHuman(king, human.Owner) && IsInBeam(origin, direction, human.Owner, range))
                _damage.TryChangeDamage(human.Owner, BeamBurn, ignoreResistances: true, origin: king);
        }

        foreach (var vehicle in _lookup.GetEntitiesInRange<MCVehicleOperatedComponent>(origin, range + 0.5f))
        {
            if (IsInBeam(origin, direction, vehicle.Owner, range))
                _damage.TryChangeDamage(vehicle.Owner, BeamBurn, origin: king, armorPiercing: 60);
        }
    }

    private bool IsInBeam(MapCoordinates origin, Vector2 direction, EntityUid target, float range)
    {
        var delta = _transform.GetWorldPosition(target) - origin.Position;
        var along = Vector2.Dot(delta, direction);
        return along > 0f && along <= range && (delta - direction * along).LengthSquared() <= 0.25f;
    }

    private bool HasSummonTargets(EntityUid king)
    {
        return GetSummonTargets(king).Any();
    }

    private IEnumerable<EntityUid> GetSummonTargets(EntityUid king)
    {
        var map = Transform(king).MapID;
        var query = EntityQueryEnumerator<MobStateComponent, TransformComponent>();
        var targets = new List<EntityUid>();
        while (query.MoveNext(out var uid, out var state, out var transform))
        {
            if (uid != king && transform.MapID == map && !_mobs.IsDead(uid) &&
                _hive.FromSameHive(king, uid))
            {
                targets.Add(uid);
            }
        }

        return targets;
    }

    private void AnnounceSummon(EntityUid king)
    {
        foreach (var member in GetSummonTargets(king))
            _popup.PopupEntity(Loc.GetString("mc-xeno-king-summon-start"), member, member);
    }

    private bool Summon(EntityUid king)
    {
        var targets = GetSummonTargets(king).ToArray();
        if (targets.Length == 0 || !_plasma.HasPlasma(king, 900))
            return false;

        _plasma.RemovePlasma(king, _plasma.GetPlasma(king));
        var destination = Transform(king).Coordinates;
        Spawn(PsychicPulse, destination);
        foreach (var target in targets)
        {
            _transform.SetCoordinates(target, destination);
            _popup.PopupEntity(Loc.GetString("mc-xeno-king-summon-end"), target, target);
        }

        return true;
    }
}
