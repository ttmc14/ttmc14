using Content.Server._MC.AI.Actions;
using Content.Server._MC.Xeno.Hive.Planning;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Robust.Shared.Prototypes;

namespace Content.Server._MC.AI.Sensors.Xeno;

public sealed partial class MCAISensorHiveEvolution : MCAISensor<MCAISensorHiveEvolution>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.2);
}

public sealed class MCAISensorHiveEvolutionSystem : MCAISensorSystem<MCAISensorHiveEvolution>
{
    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorHiveEvolution> args)
    {
        args.Memory.StateSet("Evolving", HasComp<MCAIEvolutionComponent>(entity));
        if (TryComp<MCHiveMemberComponent>(entity, out var member) && member.SuggestedCaste is { } caste &&
            member.Evolutions.TryGetValue(caste, out var variant))
        {
            entity.Comp.Memory.ContainerSet("SuggestedCaste", caste);
            entity.Comp.Memory.ContainerSet("SuggestedVariant", variant);
            return true;
        }

        entity.Comp.Memory.ContainerRemove<EntProtoId>("SuggestedCaste");
        entity.Comp.Memory.ContainerRemove<EntProtoId>("SuggestedVariant");
        return false;
    }
}
