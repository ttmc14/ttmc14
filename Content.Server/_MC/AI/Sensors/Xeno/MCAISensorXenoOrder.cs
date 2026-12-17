using Content.Shared._MC.AI;
using Content.Shared.Mobs.Systems;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Abilities.Widow.Order;
using Content.Shared._MC.Xeno.Abilities.Widow.Summon;

namespace Content.Server._MC.AI.Sensors.Xeno;

public sealed partial class MCAISensorXenoOrder : MCAISensor<MCAISensorXenoOrder>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.05f);

    [DataField]
    public string Id = string.Empty;
}

public sealed class MCAISensorXenoOrderSystem : MCAISensorSystem<MCAISensorXenoOrder>
{
    [Dependency] private readonly MobStateSystem _mobs = null!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorXenoOrder> args)
    {
        if (TryComp<MCXenoOrderComponent>(entity, out var orders))
        {
            args.Memory.StateSet("HasBrood", TryComp<MCXenoSummonComponent>(entity, out var brood) &&
                brood.SummonUids.Count > 0);
            args.Memory.StateSet("BroodFull", brood is not null && brood.SummonUids.Count >= brood.Limit);
            var found = false;
            if (brood is not null && args.Memory.StateHas("LowHealth"))
            {
                foreach (var spider in brood.SummonUids)
                {
                    if (!_mobs.IsAlive(spider) || !TryComp<MCXenoSummonedComponent>(spider, out var summoned) ||
                        summoned.OwnerUid != entity.Owner || !Ai.InReach(entity, spider, 1.3f))
                        continue;

                    args.Memory.ContainerSet("NearbySpider", spider);
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                args.Memory.ContainerRemove<EntityUid>("NearbySpider");
            }

            args.Memory.StateSet("CanAbsorb", found);
            return orders.Order == args.Sensor.Id;
        }

        if (!TryComp<MCXenoOrderReceiverComponent>(entity, out var component))
            return false;

        return component.CurrentOrder == args.Sensor.Id;
    }
}
