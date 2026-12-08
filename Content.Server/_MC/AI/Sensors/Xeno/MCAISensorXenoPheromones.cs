using System.Linq;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Heal;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._RMC14.Xenonids;
using Content.Shared._RMC14.Xenonids.Pheromones;
using Content.Shared.Mobs.Systems;

namespace Content.Server._MC.AI.Sensors.Xeno;

/// <summary>
/// Observes whether a different pheromone aura would help the agent or nearby allies.
/// </summary>
public sealed partial class MCAISensorXenoPheromones : MCAISensor<MCAISensorXenoPheromones>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(1);

    [DataField(required: true)]
    public string AuraKey = string.Empty;
}

public sealed class MCAISensorXenoPheromonesSystem : MCAISensorSystem<MCAISensorXenoPheromones>
{
    [Dependency] private readonly MCXenoHealSystem _health = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hives = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorXenoPheromones> args)
    {
        var drone = entity.Owner;
        var key = args.Sensor.AuraKey;
        var memory = entity.Comp.Memory;
        memory.ContainerRemove<XenoPheromones>(key);
        if (!TryComp<XenoPheromonesComponent>(drone, out var pheromones))
            return false;

        var active = CompOrNull<XenoActivePheromonesComponent>(drone)?.Pheromones;
        var plasma = _plasma.GetPlasmaNormalized(drone);
        if (plasma < 0.4f)
            return active is not null;

        if (active is null && plasma < 0.45f)
            return false;

        var injuryThreshold = active is XenoPheromones.Recovery or XenoPheromones.Warding ? 0.9f : 0.8f;
        var position = Transform(drone).Coordinates;
        var injured = _health.CheckHealthThreshold(drone, injuryThreshold) ||
                      _lookup.GetEntitiesInRange<XenoComponent>(position, pheromones.PheromonesRange,
                              LookupFlags.Uncontained)
                          .Any(ally => ally.Owner != drone && _hives.FromSameHive(drone, ally.Owner) &&
                                       !_mobs.IsDead(ally.Owner) &&
                                       _health.CheckHealthThreshold(ally.Owner, injuryThreshold));
        XenoPheromones? preferred = (memory.StateHas("Threatened"), injured) switch
        {
            (true, true) => XenoPheromones.Warding,
            (true, false) => XenoPheromones.Frenzy,
            (false, true) => XenoPheromones.Recovery,
            _ => null,
        };

        if (active == preferred || preferred is not null && plasma < 0.45f)
            return false;

        if (preferred is { } choice)
        {
            memory.ContainerSet(key, choice);
        }

        return true;
    }
}
