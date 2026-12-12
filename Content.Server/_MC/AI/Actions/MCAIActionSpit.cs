using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._MC.Xeno.Spit;
using Robust.Shared.Timing;

namespace Content.Server._MC.AI.Actions;

public sealed partial class MCAIActionSpit : MCAIAction<MCAIActionSpit>
{
    [DataField(required: true)]
    public string TargetKey = string.Empty;

    [DataField]
    public float Range = 7f;
}

public sealed class MCAIActionSpitSystem : MCAIActionSystem<MCAIActionSpit>
{
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly MCSharedXenoSpitSystem _spit = null!;

    protected override bool OnCanExecute(Entity<MCAIAgentComponent> entity, MCAIActionSpit action) => CanSpit(entity);

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity,
        MCAIActionSpit action,
        float frameTime)
    {
        return TrySpit(entity, action.TargetKey, action.Range)
            ? MCAIActionStatus.Finished
            : MCAIActionStatus.Failed;
    }

    internal bool TrySpit(Entity<MCAIAgentComponent> entity, string targetKey, float range)
    {
        return CanSpit(entity) && entity.Comp.Memory.ContainerTryGet<EntityUid>(targetKey, out var target) &&
            !TerminatingOrDeleted(target) && Ai.InReach(entity, target, range) &&
            _spit.TrySpit(entity, Transform(target).Coordinates, target);
    }

    private bool CanSpit(EntityUid uid)
    {
        return TryComp<MCXenoSpitComponent>(uid, out var spit) && spit.Enabled && spit.NextShot <= _timing.CurTime &&
            _plasma.HasPlasma(uid, spit.PlasmaCost.Float());
    }
}
