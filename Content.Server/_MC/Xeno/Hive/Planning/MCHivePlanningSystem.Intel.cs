using System.Numerics;
using Content.Shared.Mobs.Components;
using Robust.Shared.Map;

namespace Content.Server._MC.Xeno.Hive.Planning;

public sealed partial class MCHivePlanningSystem
{
    private const int IntelSectorSize = 8;
    private const int MinGroupSize = 2;
    private static readonly TimeSpan ContactLifetime = TimeSpan.FromSeconds(18);
    private static readonly TimeSpan VisitLifetime = TimeSpan.FromMinutes(3);

    internal void ReportObservation(EntityUid reporter, EntityCoordinates position,
        EntityCoordinates? contact, int enemyCount)
    {
        var intel = GetIntel(reporter, position.EntityId);
        var now = _timing.CurTime;
        if (intel.PruneAt <= now)
        {
            foreach (var (key, entry) in intel.Sectors)
            {
                if (TerminatingOrDeleted(key.Grid) ||
                    entry.VisitedAt + VisitLifetime <= now && entry.ObservedAt + ContactLifetime <= now &&
                    entry.HazardUntil <= now)
                {
                    intel.Sectors.Remove(key);
                }
            }

            foreach (var (target, seen) in intel.ObservedObjectives)
            {
                if (TerminatingOrDeleted(target) || seen.ObservedAt + ContactLifetime <= now)
                {
                    intel.ObservedObjectives.Remove(target);
                }
            }

            foreach (var (agent, assignment) in intel.Responses)
            {
                if (assignment.Expires <= now)
                {
                    intel.Responses.Remove(agent);
                }
            }

            intel.PruneAt = now + TimeSpan.FromSeconds(10);
        }

        GetOrAddSector(intel, position).VisitedAt = now;
        ReportReconTargets(intel, reporter, position, now);
        if (contact is not { } sighting)
            return;

        var sector = GetOrAddSector(intel, sighting);
        sector.Contact = sighting;
        sector.Reporter = reporter;
        sector.EnemyCount = enemyCount;
        sector.ObservedAt = now;
    }

    private void ReportReconTargets(MCHiveIntelComponent intel, EntityUid reporter, EntityCoordinates position,
        TimeSpan now)
    {
        GetObjectives(position.EntityId);
        var index = Comp<MCHiveObjectiveComponent>(position.EntityId);
        foreach (var target in index.ObservableTargets)
        {
            if (TerminatingOrDeleted(target) || Transform(target).GridUid != position.EntityId)
                continue;

            var coordinates = _transform.WithEntityId(Transform(target).Coordinates, position.EntityId);
            if (Vector2.DistanceSquared(position.Position, coordinates.Position) > 196f ||
                !_ai.InReach(reporter, target, 14f))
                continue;

            EntityUid? carrier = null;
            for (var parent = Transform(target).ParentUid; parent.IsValid() && parent != position.EntityId;
                 parent = Transform(parent).ParentUid)
            {
                if (HasComp<MobStateComponent>(parent))
                {
                    carrier = parent;
                    break;
                }
            }

            intel.ObservedObjectives[target] = new MCHiveReconSighting(coordinates, carrier, reporter, now);
        }
    }

    internal void ReportHazard(EntityUid reporter, EntityCoordinates position, TimeSpan lifetime)
    {
        var sector = GetOrAddSector(GetIntel(reporter, position.EntityId), position);
        var expires = _timing.CurTime + lifetime;
        if (expires > sector.HazardUntil)
        {
            sector.HazardUntil = expires;
        }
    }

    internal TimeSpan? GetScoutSectorAge(EntityUid agent, EntityCoordinates site)
    {
        var intel = GetIntel(agent, site.EntityId);
        if (!intel.Sectors.TryGetValue(Sector(site), out var sector))
            return VisitLifetime;

        var now = _timing.CurTime;
        if (sector.HazardUntil > now || sector.EnemyCount > 0 && sector.ObservedAt + ContactLifetime > now)
            return null;

        return sector.VisitedAt == TimeSpan.Zero ? VisitLifetime : now - sector.VisitedAt;
    }

    internal EntityCoordinates? GetIntelAssignment(EntityUid agent, EntityCoordinates current)
    {
        var intel = GetIntel(agent, current.EntityId);
        return intel.Responses.TryGetValue(agent, out var assignment) && assignment.Expires > _timing.CurTime &&
            assignment.Site.EntityId == current.EntityId &&
            intel.Sectors.TryGetValue(Sector(assignment.Site), out var sector) &&
            sector.HazardUntil <= _timing.CurTime &&
            sector.ObservedAt + ContactLifetime > _timing.CurTime && !_ai.RecentlyUnreachable(agent, sector.Contact)
            ? sector.Contact
            : null;
    }

    private static MCHiveIntelSector GetOrAddSector(MCHiveIntelComponent intel, EntityCoordinates site)
    {
        var key = Sector(site);
        if (!intel.Sectors.TryGetValue(key, out var sector))
        {
            sector = new MCHiveIntelSector();
            intel.Sectors.Add(key, sector);
        }

        return sector;
    }

    private static (EntityUid Grid, Vector2i Sector) Sector(EntityCoordinates site)
    {
        return (site.EntityId, (site.Position / IntelSectorSize).Floored());
    }
}
