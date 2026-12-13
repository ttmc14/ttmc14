using System.Linq;
using System.Numerics;
using Content.Server._MC.AI;
using Content.Shared._MC.AI;
using Robust.Shared.Map;

namespace Content.Server._MC.Xeno.Hive.Planning;

public sealed partial class MCHivePlanningSystem
{
    private sealed record RaidSurvey(RaidMiner[] Miners, RaidContact[] Contacts);
    private readonly record struct RaidMiner(EntityUid Target, Vector2 Position, EntityUid? ReservedBy);
    private readonly record struct RaidContact(EntityCoordinates Site, int Capacity, float AgePenalty);

    private Dictionary<EntityUid, RaidSurvey> SurveyRaid(List<Unit> units)
    {
        var surveys = new Dictionary<EntityUid, RaidSurvey>();
        var now = _timing.CurTime;
        var pruned = new HashSet<EntityUid>();
        foreach (var group in units.Where(unit => unit.Raider).GroupBy(unit => unit.Grid))
        {
            var grid = group.Key;
            var intel = GetIntel(group.First().Uid, grid);
            var ownerUid = _hives.GetHive(group.First().Uid)?.Owner ?? grid;
            if (pruned.Add(ownerUid))
            {
                PruneMiners(intel, ownerUid);
            }

            var miners = new List<RaidMiner>();
            foreach (var miner in GetObjectives(grid).Miners)
            {
                if (!IsRunningMiner(miner) || Transform(miner).MapID != Transform(grid).MapID)
                    continue;

                EntityUid? owner = null;
                if (intel.Miners.TryGetValue(miner, out var reservation) && reservation.Expires > now)
                {
                    owner = reservation.Agent;
                }

                var position = _transform.WithEntityId(Transform(miner).Coordinates, grid).Position;
                miners.Add(new RaidMiner(miner, position, owner));
            }

            var contacts = new List<RaidContact>();
            foreach (var (key, sector) in intel.Sectors)
            {
                var age = now - sector.ObservedAt;
                if (key.Grid != grid || sector.EnemyCount < MinGroupSize || age >= ContactLifetime ||
                    sector.HazardUntil > now)
                    continue;

                contacts.Add(new RaidContact(sector.Contact, Math.Min(sector.EnemyCount, 4),
                    (float) (age / ContactLifetime) * 20f));
            }

            surveys[grid] = new RaidSurvey(miners.ToArray(), contacts.ToArray());
        }

        return surveys;
    }

    private static Assignment ChooseRaidOrder(Assignment assignment, RaidSurvey raid,
        HashSet<EntityUid> miners, Dictionary<EntityCoordinates, int> responders)
    {
        var unit = assignment.Unit;
        EntityUid? chosenMiner = null;
        var best = float.MaxValue;
        foreach (var miner in raid.Miners)
        {
            if (miners.Contains(miner.Target) || unit.ExcludedTargets?.Contains(miner.Target) == true ||
                miner.ReservedBy is { } owner && owner != unit.Uid)
                continue;

            var score = Vector2.Distance(unit.Position, miner.Position) -
                (miner.ReservedBy == unit.Uid ? 8f : 0f);
            if (score >= best)
                continue;

            best = score;
            chosenMiner = miner.Target;
        }

        if (chosenMiner is { } target)
        {
            miners.Add(target);
            return assignment with { Miner = target };
        }

        best = float.MaxValue;
        EntityCoordinates? response = null;
        foreach (var contact in raid.Contacts)
        {
            if (responders.GetValueOrDefault(contact.Site) >= contact.Capacity)
                continue;

            var score = Vector2.Distance(unit.Position, contact.Site.Position) + contact.AgePenalty;
            if (score >= best)
                continue;

            best = score;
            response = contact.Site;
        }

        if (response is { } site)
        {
            responders[site] = responders.GetValueOrDefault(site) + 1;
        }

        return assignment with { Response = response };
    }

    private void ApplyRaidAssignment(Assignment assignment)
    {
        var unit = assignment.Unit;
        if (!unit.Raider || !TryComp<MCAIAgentComponent>(unit.Uid, out var agent) ||
            !MCAISystem.AllowsWork(agent.Memory) || agent.Memory.StateHas(MCAIFacts.Enemy))
            return;

        var intel = GetIntel(unit.Uid, unit.Grid);
        if (assignment.Miner is { } miner && CanReserveMiner(unit.Uid, unit.Grid, miner) &&
            !_ai.RecentlyUnreachable(unit.Uid, miner))
        {
            ReserveMiner(unit.Uid, unit.Grid, miner);
            intel.Responses.Remove(unit.Uid);
            return;
        }

        if (intel.MinerByRaider.TryGetValue(unit.Uid, out var previous))
        {
            ReleaseMiner(unit.Uid, unit.Grid, previous);
        }

        if (assignment.Response is { } site && intel.Sectors.TryGetValue(Sector(site), out var sector) &&
            sector.ObservedAt + ContactLifetime > _timing.CurTime)
        {
            intel.Responses[unit.Uid] = new MCHiveResponseAssignment(site, _timing.CurTime + TimeSpan.FromSeconds(5));
        }
        else
        {
            intel.Responses.Remove(unit.Uid);
        }
    }
}
