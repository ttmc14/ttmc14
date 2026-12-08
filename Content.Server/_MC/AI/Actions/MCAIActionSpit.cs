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

    protected override bool OnCanExecute(Entity<MCAIAgentComponent> entity, MCAIActionSpit action) =>
        TryComp<MCXenoSpitComponent>(entity, out var spit)
        && spit.Enabled
        && spit.NextShot <= _timing.CurTime
        && _plasma.HasPlasma(entity, spit.PlasmaCost.Float());

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity,
        MCAIActionSpit action,
        float frameTime)
    {
        if (!entity.Comp.Memory.ContainerTryGet<EntityUid>(action.TargetKey, out var target) ||
            !Ai.InReach(entity, target, action.Range))
            return MCAIActionStatus.Failed;

        return _spit.TrySpit(entity, Transform(target).Coordinates, target)
            ? MCAIActionStatus.Finished
            : MCAIActionStatus.Failed;
    }
}
