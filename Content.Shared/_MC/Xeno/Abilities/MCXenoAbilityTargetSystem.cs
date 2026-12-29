using Content.Shared._MC.Damage;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._RMC14.Entrenching;
using Content.Shared._RMC14.Marines;
using Content.Shared._RMC14.Synth;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.Damage;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Abilities;

/// <summary>
/// Determines which entities xeno abilities can affect. Mobs are identified by their mob state.
/// The Vehicle tag takes precedence over mob state. Vehicles are structures and are valid
/// targets by default, including for area damage. Other structures follow the ability's
/// structure rules.
/// Each ability still owns its range, obstruction and on-hit effects.
/// </summary>
public sealed partial class MCXenoAbilityTargetSystem : EntitySystem
{
    private static readonly ProtoId<TagPrototype> VehicleTag = "MCVehicle";

    [Dependency] private MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private MobStateSystem _mobState = null!;
    [Dependency] private TagSystem _tag = null!;
    [Dependency] private XenoSystem _xeno = null!;

    /// <summary>
    /// Returns whether the target participates in mob state and can be considered for mob effects.
    /// </summary>
    public bool IsMob(EntityUid target) => HasComp<MobStateComponent>(target) && !IsVehicle(target);

    /// <summary>
    /// Returns whether the target has entered the dead mob state.
    /// </summary>
    public bool IsDead(EntityUid target) => _mobState.IsDead(target) && !IsVehicle(target);

    /// <summary>
    /// Returns whether the target is a xeno rather than a vehicle with mob components.
    /// </summary>
    public bool IsXeno(EntityUid target) => HasComp<XenoComponent>(target) && !IsVehicle(target);

    /// <summary>
    /// Returns whether the target is a marine rather than a vehicle with marine components.
    /// </summary>
    public bool IsMarine(EntityUid target) => HasComp<MarineComponent>(target) && !IsVehicle(target);

    /// <summary>
    /// Returns whether the target is an organic humanoid that can be fed on.
    /// </summary>
    public bool IsOrganicHuman(EntityUid target) =>
        HasComp<HumanoidAppearanceComponent>(target) && !HasComp<SynthComponent>(target) &&
        !IsXeno(target) && !IsVehicle(target);

    /// <summary>
    /// Returns whether the target is a living xeno from the caster's hive or is the caster itself.
    /// </summary>
    public bool IsLivingHiveMember(EntityUid attacker, EntityUid target) =>
        IsXeno(target) && !IsDead(target) && (attacker == target || _hive.FromSameHive(attacker, target));

    /// <summary>
    /// Returns whether the target is an existing vehicle or a mob that has not died.
    /// This check permits allies and the caster for effects that can affect them.
    /// </summary>
    public bool IsLivingTarget(EntityUid target) =>
        (IsMob(target) || IsVehicle(target)) && !IsDead(target) && !TerminatingOrDeleted(target);

    /// <summary>
    /// Returns whether the target is a vehicle, marine or xeno that can receive a physical combat effect.
    /// </summary>
    public bool IsLivingCombatant(EntityUid target) =>
        (HasComp<MarineComponent>(target) || HasComp<XenoComponent>(target) || IsVehicle(target)) &&
        !IsDead(target) && !TerminatingOrDeleted(target);

    /// <summary>
    /// Returns whether the target carries the Vehicle tag. Abilities can use this to apply
    /// vehicle-specific effects or damage modifiers.
    /// </summary>
    public bool IsVehicle(EntityUid target) => _tag.HasTag(target, VehicleTag);

    /// <summary>
    /// Returns whether the target has a damage container for direct damage.
    /// </summary>
    public bool IsDamageable(EntityUid target) => HasComp<DamageableComponent>(target);

    /// <summary>
    /// Returns whether the target receives structure damage modifiers.
    /// </summary>
    public bool IsStructure(EntityUid target) =>
        IsVehicle(target) || IsDamageable(target) && !HasComp<MobStateComponent>(target);

    /// <summary>
    /// Returns whether the target is distinct from the attacker, exists, is outside the
    /// attacker's hive and satisfies the ability's death rule.
    /// A target with no mob state has no mob death state and uses its own destruction lifecycle.
    /// </summary>
    public bool IsEnemy(EntityUid attacker, EntityUid target, bool affectOnDead = false) =>
        attacker != target && !TerminatingOrDeleted(target) &&
        (affectOnDead || !IsDead(target)) && !_hive.FromSameHive(attacker, target);

    /// <summary>
    /// Accepts untargeted actions, mobs and vehicles by default. Other structures require
    /// the ability to allow structure targeting.
    /// </summary>
    public bool CanTarget(
        EntityUid attacker,
        EntityUid? target,
        bool affectOnStructures = false,
        bool affectOnDead = false) =>
        target is not { } uid ||
        (IsMob(uid) || IsVehicle(uid) || affectOnStructures && IsStructure(uid)) &&
        IsEnemy(attacker, uid, affectOnDead);

    /// <summary>
    /// Returns whether a hostile mob, vehicle, barricade or opted-in structure can receive area damage.
    /// </summary>
    public bool CanAreaAttackTarget(EntityUid attacker, EntityUid target) =>
        (IsMob(target) || IsVehicle(target) || HasComp<BarricadeComponent>(target) ||
            HasComp<MCXenoAreaDamageTargetComponent>(target)) &&
        IsEnemy(attacker, target);

    /// <summary>
    /// Accepts hostile vehicles and applies the shared RMC combat rules to mob targets.
    /// </summary>
    public bool CanAttackCombatant(EntityUid attacker, EntityUid target) =>
        IsVehicle(target) ? CanTarget(attacker, target) : IsMob(target) && _xeno.CanAbilityAttackTarget(attacker, target);
}
