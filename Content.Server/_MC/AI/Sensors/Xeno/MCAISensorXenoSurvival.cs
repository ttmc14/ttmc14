using System.Numerics;
using Content.Server._MC.AI.Hive;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Heal;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Server._MC.AI.Sensors.Xeno;

/// <summary>
/// Supplies the survival presets with danger, recovery and shelter facts.
/// </summary>
public sealed partial class MCAISensorXenoSurvival : MCAISensor<MCAISensorXenoSurvival>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.24);
}

public sealed class MCAISensorXenoSurvivalSystem : MCAISensorSystem<MCAISensorXenoSurvival>
{
    private const string RetreatSite = "RetreatSite";
    private const string RecoverySite = "RecoverySite";
    private const string ShelterCheckedUntil = "ShelterCheckedUntil";
    private const string ShelterThreat = "ShelterThreat";
    private const float WithdrawHealth = 0.45f;
    private const float SeekRecoveryHealth = 0.75f;
    private const float RecoveredHealth = 0.9f;

    [Dependency] private readonly MCAIXenoPerceptionSystem _perception = null!;
    [Dependency] private readonly MCAIXenoShelterSystem _shelter = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly MCXenoHealSystem _health = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly IGameTiming _timing = null!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorXenoSurvival> args)
    {
        var memory = entity.Comp.Memory;
        var transform = Transform(entity);
        if (transform.GridUid is not { } grid || !TryComp<XenoComponent>(entity, out var xeno) ||
            !TryComp<MCAIXenoPerceptionComponent>(entity, out var perception))
        {
            SetDestination(memory, null, false, false, false);
            return false;
        }

        var location = _transform.WithEntityId(transform.Coordinates, grid);
        var contacts = _perception.Observe((entity.Owner, perception), location);
        var danger = _perception.GetDanger((entity.Owner, perception), grid);
        var threatened = contacts.Count != 0 || danger is not null;
        var larva = xeno.Tier == 0;
        var wasRetreating = memory.StateHas("Retreat");
        var wounded = _health.CheckHealthThreshold(entity,
            memory.StateHas("HealthRecovery") || wasRetreating ? RecoveredHealth : SeekRecoveryHealth);
        var plasmaThreshold = memory.StateHas("PlasmaRecovery") ? 0.85f : 0.25f;
        var depleted = !larva && _plasma.GetPlasmaNormalized(entity) < plasmaThreshold;
        memory.StateSet("HealthRecovery", wounded);
        memory.StateSet("PlasmaRecovery", depleted);

        var previous = GetDestination(entity, wasRetreating ? RetreatSite : RecoverySite, grid);
        var leaving = wasRetreating && previous is { } old &&
                      Vector2.DistanceSquared(old.Position, location.Position) > 0.16f;
        var retreat = threatened && (larva ||
            wounded && (wasRetreating || _health.CheckHealthThreshold(entity, WithdrawHealth)) ||
            Outnumbered(entity, location, contacts));
        if (retreat || leaving)
        {
            var nearest = NearestContact(location, contacts);
            if (retreat && !wasRetreating && danger is null && nearest is { } seen)
            {
                _perception.RememberDanger((entity.Owner, perception), seen);
            }

            var refuge = retreat
                ? FindDestination(entity, location, contacts, danger, nearest ?? danger, wasRetreating, previous, true)
                : previous;
            SetDestination(memory, refuge, true, false, AtShelter(entity, location, refuge));
            return threatened;
        }

        if (!threatened && (wounded || depleted || larva))
        {
            var refuge = FindDestination(entity, location, contacts, danger, danger, !wasRetreating,
                wasRetreating ? null : previous, false);
            SetDestination(memory, refuge, false, refuge is not null, AtShelter(entity, location, refuge));
            return threatened;
        }

        SetDestination(memory, null, false, false, false);
        memory.ContainerRemove<TimeSpan>(ShelterCheckedUntil);
        memory.ContainerRemove<EntityCoordinates>(ShelterThreat);
        return threatened;
    }

    private bool AtShelter(EntityUid entity, EntityCoordinates location, EntityCoordinates? refuge)
    {
        return refuge is { } site && Vector2.DistanceSquared(site.Position, location.Position) <= 0.16f &&
               _shelter.IsShelter(entity, location);
    }

    private EntityCoordinates? FindDestination(Entity<MCAIAgentComponent> entity, EntityCoordinates location,
        IReadOnlyList<MCAIXenoContact> contacts, EntityCoordinates? damage, EntityCoordinates? threat,
        bool samePurpose, EntityCoordinates? previous, bool retreat)
    {
        var memory = entity.Comp.Memory;
        if (samePurpose && memory.ContainerTryGet<TimeSpan>(ShelterCheckedUntil, out var nextCheck) &&
            nextCheck > _timing.CurTime &&
            (threat is null && !memory.ContainerTryGet<EntityCoordinates>(ShelterThreat, out _) ||
             threat is { } position && memory.ContainerTryGet<EntityCoordinates>(ShelterThreat, out var last) &&
             last.EntityId == position.EntityId && Vector2.DistanceSquared(last.Position, position.Position) < 4f))
            return previous;

        memory.ContainerSet(ShelterCheckedUntil, _timing.CurTime + TimeSpan.FromSeconds(1.2));
        if (threat is { } contact)
        {
            memory.ContainerSet(ShelterThreat, contact);
        }
        else
        {
            memory.ContainerRemove<EntityCoordinates>(ShelterThreat);
        }

        var site = _shelter.FindRecoverySite(entity, location, contacts, damage, previous);
        return retreat
            ? site ?? _shelter.FindEscapeSite(entity, location, contacts, damage, previous) ?? location
            : site;
    }

    private EntityCoordinates? GetDestination(Entity<MCAIAgentComponent> entity, string key, EntityUid grid)
    {
        var memory = entity.Comp.Memory;
        if (!memory.ContainerTryGet<EntityCoordinates>(key, out var site))
            return null;

        if (site.EntityId == grid && !Ai.RecentlyUnreachable(entity, site))
            return site;

        memory.ContainerRemove<TimeSpan>(ShelterCheckedUntil);
        return null;
    }

    private static void SetDestination(MCAIMemory memory, EntityCoordinates? site,
        bool retreat, bool recover, bool arrived)
    {
        memory.StateSet("Retreat", retreat);
        memory.StateSet("Recover", recover);
        memory.StateSet("AtShelter", arrived);
        var key = retreat ? RetreatSite : RecoverySite;
        memory.ContainerRemove<EntityCoordinates>(retreat ? RecoverySite : RetreatSite);
        if (site is { } destination)
        {
            memory.ContainerSet(key, destination);
        }
        else
        {
            memory.ContainerRemove<EntityCoordinates>(key);
        }
    }

    private bool Outnumbered(EntityUid uid, EntityCoordinates location, IReadOnlyList<MCAIXenoContact> contacts)
    {
        if (contacts.Count < 3)
            return false;

        var threats = 0;
        foreach (var contact in contacts)
        {
            if (Vector2.DistanceSquared(location.Position, contact.Coordinates.Position) <= 49f)
                threats++;
        }

        if (threats <= 2)
            return false;

        foreach (var ally in _lookup.GetEntitiesInRange<XenoComponent>(location, 6f, LookupFlags.Uncontained))
        {
            if (ally.Owner != uid && ally.Comp.Tier > 0 && _hive.FromSameHive(uid, ally.Owner) &&
                _mobs.IsAlive(ally.Owner) && !_health.CheckHealthThreshold(ally.Owner, 0.35f) && --threats <= 2)
                return false;
        }

        return true;
    }

    private static EntityCoordinates? NearestContact(EntityCoordinates location,
        IReadOnlyList<MCAIXenoContact> contacts)
    {
        var best = float.MaxValue;
        EntityCoordinates? nearest = null;
        foreach (var contact in contacts)
        {
            var distance = Vector2.DistanceSquared(location.Position, contact.Coordinates.Position);
            if (distance >= best)
                continue;

            best = distance;
            nearest = contact.Coordinates;
        }

        return nearest;
    }
}
