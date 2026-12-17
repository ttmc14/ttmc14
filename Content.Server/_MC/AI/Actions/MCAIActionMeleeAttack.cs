using Content.Server.CombatMode;
using Content.Server.Weapons.Melee;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared.Mobs.Systems;
using Content.Shared.MouseRotator;
using Content.Shared.Movement.Components;
using Robust.Shared.Timing;

namespace Content.Server._MC.AI.Actions;

public sealed partial class MCAIActionMeleeAttack : MCAIAction<MCAIActionMeleeAttack>
{
    [DataField]
    public string TargetKey = string.Empty;

    [DataField]
    public float Range = 1.5f;
}

public sealed partial class MCAIActionMeleeAttackSystem : MCAIActionSystem<MCAIActionMeleeAttack>
{
    [Dependency] private readonly MeleeWeaponSystem _weapon = null!;
    [Dependency] private readonly CombatModeSystem _combatMode = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly MobStateSystem _mobState = null!;

    protected override void OnActionStartup(Entity<MCAIAgentComponent> entity, ref MCAIActionStartupEvent<MCAIActionMeleeAttack> args)
    {
        RemComp<MouseRotatorComponent>(entity);
        RemComp<NoRotateOnMoveComponent>(entity);

        _combatMode.SetInCombatMode(entity, true);
    }

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity, MCAIActionMeleeAttack action, float frameTime)
    {
        if (!entity.Comp.Memory.ContainerTryGet<EntityUid>(action.TargetKey, out var targetUid))
            return MCAIActionStatus.Failed;

        if (_mobState.IsDead(targetUid))
            return MCAIActionStatus.Finished;

        if (!_weapon.TryGetWeapon(entity, out var weaponUid, out var meleeWeaponComponent))
            return MCAIActionStatus.Failed;

        if (!Ai.InReach(entity, targetUid, action.Range))
            return MCAIActionStatus.Failed;

        if (meleeWeaponComponent.NextAttack > _timing.CurTime)
            return MCAIActionStatus.Running;

        if (_weapon.AttemptLightAttack(entity, weaponUid, meleeWeaponComponent, targetUid))
            return MCAIActionStatus.Finished;

        Ai.DeferTarget(entity, action.TargetKey, targetUid);
        return MCAIActionStatus.Failed;
    }

    protected override void OnActionShutdown(Entity<MCAIAgentComponent> entity, ref MCAIActionShutdownEvent<MCAIActionMeleeAttack> args)
    {
        _combatMode.SetInCombatMode(entity, false);
    }
}
