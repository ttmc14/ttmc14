using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Abilities.General.Psydrain;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared.Mobs.Systems;

namespace Content.Server._MC.AI.Sensors.Xeno;

public sealed partial class MCAISensorXenoPsydrainable : MCAISensorNearestComponent<MCAISensorXenoPsydrainable>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(1);
}

public sealed class MCAISensorXenoPsydrainableSystem :
    MCAISensorNearestWithComponentSystem<MCAISensorXenoPsydrainable, MCXenoPsydrainableComponent>
{
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly MobStateSystem _mobState = null!;

    protected override bool IsCandidate(EntityUid agent, EntityUid candidate, MCAISensorXenoPsydrainable sensor)
    {
        return _hive.HasHive(agent) && _mobState.IsDead(candidate) &&
               Comp<MCXenoPsydrainableComponent>(candidate).Available;
    }
}
