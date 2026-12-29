using System.Numerics;
using Content.Shared._MC.Knockback;
using Content.Shared._MC.StatusEffects.Stun;
using Content.Shared._MC.Stun;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._RMC14.CameraShake;
using Content.Shared._RMC14.Emote;
using Content.Shared._RMC14.Entrenching;
using Content.Shared._RMC14.Power;
using Content.Shared._RMC14.Xenonids.Hive;
using Content.Shared.Damage;

namespace Content.Shared._MC.Xeno.Abilities.Ravager.Ravage;

public sealed class MCXenoRavageSystem : MCXenoAbilitySystem<MCXenoRavageComponent, MCXenoRavageActionEvent>
{
    [Dependency] private readonly EntityLookupSystem _entityLookup = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;

    [Dependency] private readonly SharedRMCEmoteSystem _rmcEmote = default!;
    [Dependency] private readonly RMCCameraShakeSystem _rmcCameraShake = default!;

    [Dependency] private readonly MCKnockbackSystem _mcKnockback = null!;
    [Dependency] private readonly MCStunSystem _mcStun = null!;

    protected override void OnUse(Entity<MCXenoRavageComponent> entity, ref MCXenoRavageActionEvent args)
    {
        var origin = _transform.GetMapCoordinates(entity);

        var position = origin.Position;
        var localRotation = Transform(entity).LocalRotation;

        var rotation = localRotation - Angle.FromDegrees(180);
        var direction = (localRotation - Angle.FromDegrees(90)).ToVec();

        var effectCoords = Transform(entity).Coordinates.Offset(direction * 1.25f);
        ServerSpawnAttachedTo(entity.Comp.EffectEntId, effectCoords, localRotation);
        // ServerSpawnAttachedTo(entity.Comp.EffectEntId, entity.Owner.ToCoordinates(Vector2.UnitY * -1.25f));

        var aabb = new Box2Rotated(new Box2(position.X - 1, position.Y + 1.5f, position.X + 1, position.Y), rotation, position);

        _rmcEmote.TryEmoteWithChat(entity, entity.Comp.EffectEmote);

        foreach (var uid in _entityLookup.GetEntitiesIntersecting(origin.MapId, aabb))
        {
            if (!Targets.IsEnemy(entity, uid))
                continue;

            var isVehicle = Targets.IsVehicle(uid);
            if (Targets.IsLivingCombatant(uid) || HasComp<BarricadeComponent>(uid) || HasComp<RMCApcComponent>(uid))
            {
                ApplyEffect(uid, entity, direction, isVehicle);
            }
        }
    }

    private void ApplyEffect(EntityUid target, EntityUid attacker, Vector2 direction, bool isVehicle)
    {
        var damage = GetDamage(attacker);
        var armorPiercing = GetArmorPiercing(attacker);

        _damageable.TryChangeDamage(target, damage, origin: attacker, tool: attacker, armorPiercing: armorPiercing);
        if (!isVehicle)
        {
            _mcKnockback.Knockback(target, direction, 1, 5);
            _rmcCameraShake.ShakeCamera(target, 2, 1);
            _mcStun.Paralyze(target, TimeSpan.FromSeconds(1));
        }

        RaiseEffect(attacker, target);
    }
}
