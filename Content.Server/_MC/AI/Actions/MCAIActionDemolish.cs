using Content.Server._MC.Xeno.Hive.Planning;
using Content.Server.Weapons.Melee;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Engineering.Miners.Components;
using Content.Shared._RMC14.Power;
using Content.Shared.Damage;
using Robust.Shared.Timing;

namespace Content.Server._MC.AI.Actions;

public sealed partial class MCAIActionDemolish : MCAIAction<MCAIActionDemolish>
{
    [DataField(required: true)]
    public string TargetKey = string.Empty;

    [ViewVariables]
    public EntityUid? PreviousTarget;

    [ViewVariables]
    public float PreviousDamage;

    [ViewVariables]
    public TimeSpan ProgressAt;
}

public sealed class MCAIActionDemolishSystem : MCAIActionSystem<MCAIActionDemolish>
{
    [Dependency] private readonly MCAIDemolitionSystem _demolition = null!;
    [Dependency] private readonly MCHivePlanningSystem _hive = null!;
    [Dependency] private readonly MeleeWeaponSystem _melee = null!;
    [Dependency] private readonly SharedRMCPowerSystem _power = null!;
    [Dependency] private readonly IGameTiming _timing = null!;

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity, MCAIActionDemolish action,
        float frameTime)
    {
        if (!entity.Comp.Memory.ContainerTryGet<EntityUid>(action.TargetKey, out var target) ||
            TerminatingOrDeleted(target))
            return MCAIActionStatus.Finished;

        if (!MCAISystem.AllowsWork(entity.Comp.Memory) || entity.Comp.Memory.StateHas(MCAIFacts.Enemy) ||
            !_demolition.InReach(entity, target))
            return Defer(entity, action, target);

        if (HasComp<MCAIReconTargetComponent>(target))
        {
            Ai.DeferTarget(entity, action.TargetKey, target, TimeSpan.FromMinutes(1));
            return MCAIActionStatus.Finished;
        }

        if (_demolition.IsProtected(target))
            return MCAIActionStatus.Finished;

        if (TryComp<RMCFusionReactorComponent>(target, out var reactor))
        {
            if (!_power.CanSabotageReactor((target, reactor)))
                return MCAIActionStatus.Finished;

            return _demolition.TrySabotageReactor(entity, target)
                ? MCAIActionStatus.Running
                : Defer(entity, action, target);
        }

        var isMiner = TryComp<MCMinerComponent>(target, out var miner);
        if (isMiner && miner!.State != MCMinerState.Running)
        {
            action.PreviousTarget = null;
            if (Transform(entity).GridUid is { } grid)
            {
                _hive.ReleaseMiner(entity, grid, target);
            }

            return MCAIActionStatus.Finished;
        }

        var canBreak = _demolition.TryGetBreakDamage(target, out var remaining);
        var special = isMiner ||
                      TryComp<RMCApcComponent>(target, out var apc) && _power.CanBreakApc((target, apc)) ||
                      _demolition.CanBreakLight(target);
        var hasWeapon = _melee.TryGetWeapon(entity, out var weapon, out var melee);
        if (!hasWeapon || !special && (!canBreak || remaining >= 200f))
        {
            var estimate = hasWeapon && canBreak
                ? _demolition.EstimateMeleeSeconds(entity, remaining, weapon, melee!) : null;
            if (_demolition.TryUseAcid(entity, target, estimate))
                return MCAIActionStatus.Running;
        }

        if (!canBreak && !special)
            return MCAIActionStatus.Finished;

        var damage = TryComp<DamageableComponent>(target, out var damageable) ? damageable.TotalDamage.Float() : 0f;
        if (action.PreviousTarget != target || damage > action.PreviousDamage)
        {
            action.ProgressAt = _timing.CurTime;
            action.PreviousTarget = target;
            action.PreviousDamage = damage;
        }

        if (!hasWeapon || _timing.CurTime - action.ProgressAt > TimeSpan.FromSeconds(7))
            return Defer(entity, action, target);

        if (melee!.NextAttack <= _timing.CurTime &&
            !_melee.AttemptLightAttack(entity, weapon, melee, target, requireCombatMode: false))
            return Defer(entity, action, target);

        return MCAIActionStatus.Running;
    }

    private MCAIActionStatus Defer(Entity<MCAIAgentComponent> entity, MCAIActionDemolish action, EntityUid target)
    {
        action.PreviousTarget = null;
        Ai.DeferTarget(entity, action.TargetKey, target);
        return MCAIActionStatus.Failed;
    }
}
