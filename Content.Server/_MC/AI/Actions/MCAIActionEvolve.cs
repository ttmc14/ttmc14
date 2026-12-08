using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Evolution;
using Content.Shared._RMC14.Xenonids.Evolution;
using Content.Shared.DoAfter;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC;
using Robust.Shared.Prototypes;

namespace Content.Server._MC.AI.Actions;

public sealed partial class MCAIActionEvolve : MCAIAction<MCAIActionEvolve>;

public sealed class MCAIActionEvolveSystem : MCAIActionSystem<MCAIActionEvolve>
{
    [Dependency] private readonly XenoEvolutionSystem _evolution = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCAIEvolutionComponent, XenoEvolutionDoAfterEvent>(OnEvolutionFinished,
            after: [typeof(XenoEvolutionSystem)]);
        SubscribeLocalEvent<MCAIEvolutionComponent, MCXenoResolveAICasteEvent>(OnResolveCaste);
    }

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity,
        MCAIActionEvolve action, float frameTime)
    {
        if (!entity.Comp.Memory.ContainerTryGet<EntProtoId>("SuggestedCaste", out var selected) ||
            !entity.Comp.Memory.ContainerTryGet<EntProtoId>("SuggestedVariant", out var variant) ||
            !TryComp<XenoEvolutionComponent>(entity, out var evolution))
            return MCAIActionStatus.Failed;

        var pending = EnsureComp<MCAIEvolutionComponent>(entity);
        pending.Caste = selected;
        pending.Variant = variant;
        _evolution.StartEvolution((entity.Owner, evolution), selected, autonomous: true);
        if (HasComp<ActiveDoAfterComponent>(entity) || TerminatingOrDeleted(entity))
            return MCAIActionStatus.Finished;

        RemCompDeferred<MCAIEvolutionComponent>(entity);
        return MCAIActionStatus.Failed;
    }

    private void OnResolveCaste(Entity<MCAIEvolutionComponent> entity, ref MCXenoResolveAICasteEvent args)
    {
        if (!HasComp<ActiveNPCComponent>(entity) || !_mobs.IsAlive(entity) || args.Caste != entity.Comp.Caste ||
            !TryComp<MCAIAgentComponent>(entity, out var agent) ||
            agent.Memory.StateHas("Retreat") || agent.Memory.StateHas("Enemy"))
            return;

        args.Variant = entity.Comp.Variant;
    }

    private void OnEvolutionFinished(Entity<MCAIEvolutionComponent> entity, ref XenoEvolutionDoAfterEvent args)
    {
        RemCompDeferred<MCAIEvolutionComponent>(entity);
    }
}
