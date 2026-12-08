using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Modules;
using Content.Shared._RMC14.Xenonids.Pheromones;

namespace Content.Server._MC.AI.Actions;

/// <summary>
/// Applies the pheromone aura selected by the agent's sensor.
/// </summary>
public sealed partial class MCAIActionSetPheromones : MCAIAction<MCAIActionSetPheromones>
{
    [DataField(required: true)]
    public string AuraKey = string.Empty;
}

public sealed class MCAIActionSetPheromonesSystem : MCAIActionSystem<MCAIActionSetPheromones>
{
    [Dependency] private readonly SharedXenoPheromonesSystem _pheromones = null!;

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity,
        MCAIActionSetPheromones action, float frameTime)
    {
        if (!TryComp<XenoPheromonesComponent>(entity, out var pheromones))
            return MCAIActionStatus.Failed;

        var active = CompOrNull<XenoActivePheromonesComponent>(entity)?.Pheromones;
        var emitter = (entity.Owner, pheromones);
        if (entity.Comp.Memory.ContainerTryGet<XenoPheromones>(action.AuraKey, out var desired))
        {
            return active == desired || _pheromones.TryActivatePheromones(emitter, desired)
                ? MCAIActionStatus.Finished : MCAIActionStatus.Failed;
        }

        if (active is not null)
        {
            _pheromones.DeactivatePheromones(emitter);
        }

        return MCAIActionStatus.Finished;
    }
}
