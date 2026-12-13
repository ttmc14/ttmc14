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
/// Reports aura, plasma and injury facts for the pheromone goals.
/// </summary>
public sealed partial class MCAISensorXenoPheromones : MCAISensor<MCAISensorXenoPheromones>
{
    [DataField]
    public float CriticalHealth = 0.3f;

    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.4);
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
        var memory = args.Memory;
        if (!TryComp<XenoPheromonesComponent>(entity, out var pheromones))
            return false;

        var active = CompOrNull<XenoActivePheromonesComponent>(entity)?.Pheromones;
        var plasma = _plasma.GetPlasmaNormalized(entity);
        var injuryThreshold = active == XenoPheromones.Recovery ? 0.9f : 0.8f;
        var injured = false;
        var critical = false;
        var criticalHealth = args.Sensor.CriticalHealth;
        Observe(entity);
        foreach (var ally in _lookup.GetEntitiesInRange<XenoComponent>(Transform(entity).Coordinates,
                     pheromones.PheromonesRange, LookupFlags.Uncontained))
        {
            if (ally.Owner != entity.Owner && _hives.FromSameHive(entity.Owner, ally.Owner) &&
                !_mobs.IsDead(ally.Owner))
            {
                Observe(ally.Owner);
            }

            if (critical && injured)
            {
                break;
            }
        }

        memory.StateSet("PheromonePlasmaReady", plasma >= 0.45f);
        memory.StateSet("PheromonePlasmaLow", plasma < 0.4f);
        memory.StateSet("PheromoneInjury", injured);
        memory.StateSet("PheromoneCriticalInjury", critical);
        memory.StateSet("PheromoneWarding", active == XenoPheromones.Warding);
        memory.StateSet("PheromoneFrenzy", active == XenoPheromones.Frenzy);
        memory.StateSet("PheromoneRecovery", active == XenoPheromones.Recovery);
        return active is null;

        void Observe(EntityUid uid)
        {
            injured |= _health.CheckHealthThreshold(uid, injuryThreshold);
            critical |= _health.CheckHealthThreshold(uid, criticalHealth);
        }
    }
}
