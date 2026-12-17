using Content.Server._MC.AI;
using Content.Shared._MC.Engineering.Miners.Components;
using Content.Shared._RMC14.Power;
using Content.Shared._RMC14.TacticalMap;
using Content.Shared.NPC;

namespace Content.Server._MC.Xeno.Hive.Planning;

public sealed partial class MCHivePlanningSystem
{
    private TimeSpan _refreshObjectivesAt;

    internal (IReadOnlyList<EntityUid> Miners, IReadOnlyList<EntityUid> Reactors,
        IReadOnlyList<EntityUid> ReconTargets) GetObjectives(EntityUid grid)
    {
        if (_refreshObjectivesAt <= _timing.CurTime)
        {
            _refreshObjectivesAt = _timing.CurTime + TimeSpan.FromSeconds(0.8);
            var objectives = EntityQueryEnumerator<MCHiveObjectiveComponent>();
            while (objectives.MoveNext(out _, out var cached))
            {
                cached.Miners.Clear();
                cached.Reactors.Clear();
                cached.ReconTargets.Clear();
            }

            var miners = EntityQueryEnumerator<MCMinerComponent, TransformComponent>();
            while (miners.MoveNext(out var uid, out _, out var transform))
            {
                if (transform.MapUid is { } minerGrid)
                {
                    EnsureComp<MCHiveObjectiveComponent>(minerGrid).Miners.Add(uid);
                }
            }

            var reactors = EntityQueryEnumerator<RMCFusionReactorComponent, TransformComponent>();
            while (reactors.MoveNext(out var uid, out _, out var transform))
            {
                if (transform.MapUid is { } reactorGrid)
                {
                    EnsureComp<MCHiveObjectiveComponent>(reactorGrid).Reactors.Add(uid);
                }
            }

            var reconTargets = EntityQueryEnumerator<MCAIReconTargetComponent, TransformComponent>();
            while (reconTargets.MoveNext(out var uid, out var target, out var transform))
            {
                if (!target.ObserveOnly && transform.MapUid is { } reconGrid)
                {
                    EnsureComp<MCHiveObjectiveComponent>(reconGrid).ReconTargets.Add(uid);
                }
            }
        }

        var objective = EnsureComp<MCHiveObjectiveComponent>(Transform(grid).MapUid ?? grid);
        return (objective.Miners, objective.Reactors, objective.ReconTargets);
    }

    internal bool IsRunningMiner(EntityUid target)
    {
        return !TerminatingOrDeleted(target) && HasComp<XenoMapTrackedComponent>(target) &&
            TryComp<MCMinerComponent>(target, out var miner) && miner.State == MCMinerState.Running;
    }

    internal EntityUid? GetAssignedMiner(EntityUid agent, EntityUid grid)
    {
        var intel = GetIntel(agent, grid);
        return intel.MinerByRaider.TryGetValue(agent, out var miner) &&
            intel.Miners.TryGetValue(miner, out var reservation) && reservation.Agent == agent &&
            reservation.Expires > _timing.CurTime && IsRunningMiner(miner) &&
            Transform(miner).MapID == Transform(grid).MapID
            ? miner : null;
    }

    private bool CanReserveMiner(EntityUid agent, EntityUid grid, EntityUid miner)
    {
        if (!IsRunningMiner(miner) || Transform(miner).MapID != Transform(grid).MapID)
            return false;

        var intel = GetIntel(agent, grid);
        var now = _timing.CurTime;
        return !intel.Miners.TryGetValue(miner, out var reservation) || reservation.Agent == agent ||
            reservation.Expires <= now || !HasComp<ActiveNPCComponent>(reservation.Agent) ||
            !_mobs.IsAlive(reservation.Agent) || Transform(reservation.Agent).MapID != Transform(grid).MapID ||
            (_hives.GetHive(reservation.Agent)?.Owner ?? Transform(reservation.Agent).GridUid) !=
            (_hives.GetHive(agent)?.Owner ?? grid);
    }

    private void PruneMiners(MCHiveIntelComponent intel, EntityUid owner)
    {
        foreach (var (target, reservation) in intel.Miners)
        {
            var agent = reservation.Agent;
            if (reservation.Expires > _timing.CurTime && IsRunningMiner(target) &&
                HasComp<ActiveNPCComponent>(agent) && _mobs.IsAlive(agent) &&
                Transform(agent).MapID == Transform(target).MapID &&
                (_hives.GetHive(agent)?.Owner ?? Transform(agent).GridUid) == owner)
                continue;

            intel.Miners.Remove(target);
            intel.MinerByRaider.Remove(agent);
        }
    }

    private void ReserveMiner(EntityUid agent, EntityUid grid, EntityUid miner)
    {
        var intel = GetIntel(agent, grid);
        if (intel.MinerByRaider.Remove(agent, out var former))
        {
            intel.Miners.Remove(former);
        }

        if (intel.Miners.Remove(miner, out var replaced))
        {
            intel.MinerByRaider.Remove(replaced.Agent);
        }

        intel.Miners[miner] = new MCHiveMinerReservation(agent, _timing.CurTime + TimeSpan.FromSeconds(5));
        intel.MinerByRaider[agent] = miner;
    }

    internal void ReleaseMiner(EntityUid agent, EntityUid grid, EntityUid target)
    {
        var intel = GetIntel(agent, grid);
        if (intel.Miners.TryGetValue(target, out var reservation) && reservation.Agent == agent)
        {
            intel.Miners.Remove(target);
            intel.MinerByRaider.Remove(agent);
        }
    }

    private MCHiveIntelComponent GetIntel(EntityUid agent, EntityUid grid)
    {
        return EnsureComp<MCHiveIntelComponent>(_hives.GetHive(agent)?.Owner ?? grid);
    }
}
