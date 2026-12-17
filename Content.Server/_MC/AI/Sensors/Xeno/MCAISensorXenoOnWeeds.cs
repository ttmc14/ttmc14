using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._RMC14.Xenonids.Weeds;

namespace Content.Server._MC.AI.Sensors.Xeno;

public sealed partial class MCAISensorXenoOnWeeds : MCAISensor<MCAISensorXenoOnWeeds>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.25);
}

public sealed class MCAISensorXenoOnWeedsSystem : MCAISensorSystem<MCAISensorXenoOnWeeds>
{
    [Dependency] private readonly SharedXenoWeedsSystem _weeds = null!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorXenoOnWeeds> args)
    {
        return _weeds.IsOnWeeds(entity.Owner);
    }
}
