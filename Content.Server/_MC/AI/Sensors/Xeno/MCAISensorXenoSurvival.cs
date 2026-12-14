using System.Numerics;
using Content.Server._MC.Xeno.Hive.Planning;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Heal;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._MC.Xeno.Spit;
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
    [DataField]
    public bool WithdrawWhenThreatened;

    [DataField]
    public bool Skirmisher;

    [DataField]
    public bool EngageGroupsWhenHealthy;

    [DataField]
    public bool PreferCombatOverPlasmaRecovery;

    [DataField]
    public float WithdrawHealth = 0.45f;

    [DataField]
    public float SeekRecoveryHealth = 0.75f;

    [DataField]
    public float RecoveredHealth = 0.9f;

    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.24);
}

public sealed class MCAISensorXenoSurvivalSystem : MCAISensorSystem<MCAISensorXenoSurvival>
{
    private const string PlasmaSearchAfter = "PlasmaSearchAfter";
    internal const string RetreatSite = "RetreatSite";
    internal const string RecoverySite = "RecoverySite";
    internal const string RetreatSiteFound = "RetreatSiteFound";
    internal const string RecoverySiteFound = "RecoverySiteFound";
    internal const string ShelterThreat = "ShelterThreat";
    internal const string ShelterCheckedUntil = "ShelterCheckedUntil";

    [Dependency] private readonly MCAIXenoPerceptionSystem _perception = null!;
    [Dependency] private readonly MCXenoShelterSystem _shelter = null!;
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
            ClearSite(memory, true);
            ClearSite(memory, false);
            SetIntent(memory, false, false, false);
            return false;
        }

        var location = _transform.WithEntityId(transform.Coordinates, grid);
        var contacts = _perception.Observe((entity.Owner, perception), location);
        var danger = _perception.GetRetreatDanger((entity.Owner, perception), location);

        var rememberedNearby = danger is { } known && Vector2.DistanceSquared(known.Position, location.Position) < 324f;
        var threatened = contacts.Count != 0 || rememberedNearby;
        var larva = xeno.Tier == 0;
        var wasRetreating = memory.StateHas(MCAIFacts.Retreat);
        var wounded = _health.CheckHealthThreshold(entity,
            memory.StateHas("HealthRecovery") || wasRetreating ? args.Sensor.RecoveredHealth :
                args.Sensor.SeekRecoveryHealth);
        var plasmaThreshold = memory.StateHas("PlasmaRecovery") ? 0.85f : 0.25f;
        var depleted = !larva && _plasma.GetPlasmaNormalized(entity) < plasmaThreshold &&
                       _plasma.GetPlasma(entity) < _plasma.GetWeedRegenLimit(entity);
        memory.StateSet("HealthRecovery", wounded);
        memory.StateSet("PlasmaRecovery", depleted);

        var previous = GetDestination(entity, wasRetreating ? RetreatSite : RecoverySite, grid);
        var engage = args.Sensor.EngageGroupsWhenHealthy && !wounded && contacts.Count > 0;
        var leaving = !engage && wasRetreating && previous is { } old &&
                      Vector2.DistanceSquared(old.Position, location.Position) > 0.16f;
        var critical = _health.CheckHealthThreshold(entity, args.Sensor.WithdrawHealth);
        var surrounded = !engage && Outnumbered(entity, location, contacts);
        var isolated = contacts.Count == 1 && !contacts[0].Stationary;
        memory.StateSet("IsolatedEnemy", isolated);
        var retreat = threatened && (larva || args.Sensor.WithdrawWhenThreatened ||
            args.Sensor.Skirmisher && (!isolated || wounded) ||
            wounded && (wasRetreating || critical) || surrounded);
        if (!depleted)
        {
            memory.ContainerRemove<TimeSpan>(PlasmaSearchAfter);
        }

        if (depleted && threatened && !retreat && !args.Sensor.PreferCombatOverPlasmaRecovery)
        {
            var site = wasRetreating ? null : previous;
            if (site is null || !_shelter.IsSafeRecoverySite(entity, site.Value, contacts, danger))
            {
                ClearSite(memory, false);
                site = FindPlasmaSite(entity, location, contacts, danger);
            }

            if (site is { } destination)
            {
                ClearSite(memory, true);
                SetIntent(memory, false, true, AtShelter(entity, location, destination));
                return true;
            }

            // A ranged xeno with no affordable shot should disengage even without nearby weeds.
            retreat = args.Sensor.Skirmisher || TryComp<MCXenoSpitComponent>(entity, out var spit) &&
                      spit.Enabled && !_plasma.HasPlasma(entity, spit.PlasmaCost.Float());
        }

        if (retreat || leaving)
        {
            ClearSite(memory, false);
            var refuge = wasRetreating ? previous : null;
            if (ShouldFindSaferSite(entity, memory, location, refuge, danger))
            {
                memory.StateSet(RetreatSiteFound, false);
            }

            SetIntent(memory, true, false, AtShelter(entity, location, refuge));
            return threatened;
        }

        if (!threatened && (wounded || depleted || larva))
        {
            ClearSite(memory, true);
            var refuge = wasRetreating ? null : previous;
            if (refuge is not { } site || !_shelter.IsShelter(entity, site) ||
                ShouldFindSaferSite(entity, memory, location, refuge, danger))
            {
                ClearSite(memory, false);
                refuge = null;
            }

            SetIntent(memory, false, true, AtShelter(entity, location, refuge));
            return threatened;
        }

        ClearSite(memory, true);
        ClearSite(memory, false);
        SetIntent(memory, false, false, false);
        memory.ContainerRemove<TimeSpan>(ShelterCheckedUntil);
        memory.ContainerRemove<EntityCoordinates>(ShelterThreat);
        return threatened;
    }

    private EntityCoordinates? FindPlasmaSite(Entity<MCAIAgentComponent> entity, EntityCoordinates location,
        IReadOnlyList<MCAIXenoContact> contacts, EntityCoordinates? danger)
    {
        var memory = entity.Comp.Memory;
        if (memory.ContainerTryGet<TimeSpan>(PlasmaSearchAfter, out var retry) && retry > _timing.CurTime)
            return null;

        var site = _shelter.FindSite(entity, location, contacts, danger, null, retreat: false);
        if (site is not { } destination)
        {
            memory.ContainerSet(PlasmaSearchAfter, _timing.CurTime + TimeSpan.FromSeconds(2));
            return null;
        }

        memory.ContainerRemove<TimeSpan>(PlasmaSearchAfter);
        memory.ContainerSet(RecoverySite, destination);
        memory.StateSet(RecoverySiteFound, true);
        return destination;
    }

    private bool AtShelter(EntityUid entity, EntityCoordinates location, EntityCoordinates? refuge)
    {
        return refuge is { } site && Vector2.DistanceSquared(site.Position, location.Position) <= 0.16f &&
               _shelter.IsShelter(entity, location);
    }

    private bool ShouldFindSaferSite(EntityUid uid, MCAIMemory memory, EntityCoordinates location,
        EntityCoordinates? previous, EntityCoordinates? danger)
    {
        if (previous is null || !_shelter.IsSafeForMovement(uid, previous.Value))
            return true;

        if (danger is not { } threat || memory.ContainerTryGet<TimeSpan>(ShelterCheckedUntil, out var until) &&
            until > _timing.CurTime)
            return false;

        if (memory.ContainerTryGet<EntityCoordinates>(ShelterThreat, out var original) &&
            Vector2.DistanceSquared(original.Position, threat.Position) < 16f)
            return false;

        return Vector2.DistanceSquared(location.Position, previous.Value.Position) <= 0.25f ||
            Vector2.DistanceSquared(previous.Value.Position, threat.Position) < 144f;
    }

    private EntityCoordinates? GetDestination(Entity<MCAIAgentComponent> entity, string key, EntityUid grid)
    {
        var memory = entity.Comp.Memory;
        if (!memory.ContainerTryGet<EntityCoordinates>(key, out var site))
            return null;

        if (site.EntityId == grid && !Ai.RecentlyUnreachable(entity, site))
            return site;

        ClearSite(memory, key == RetreatSite);
        memory.ContainerRemove<TimeSpan>(ShelterCheckedUntil);
        return null;
    }

    private static void SetIntent(MCAIMemory memory, bool retreat, bool recover, bool arrived)
    {
        memory.StateSet(MCAIFacts.Retreat, retreat);
        memory.StateSet(MCAIFacts.Recover, recover);
        memory.StateSet(MCAIFacts.AtShelter, arrived);
    }

    private static void ClearSite(MCAIMemory memory, bool retreat)
    {
        memory.StateSet(retreat ? RetreatSiteFound : RecoverySiteFound, false);
        memory.ContainerRemove<EntityCoordinates>(retreat ? RetreatSite : RecoverySite);
    }

    private bool Outnumbered(EntityUid uid, EntityCoordinates location, IReadOnlyList<MCAIXenoContact> contacts)
    {
        if (contacts.Count < 3)
            return false;

        var threats = 0;
        foreach (var contact in contacts)
        {
            if (Vector2.DistanceSquared(location.Position, contact.Coordinates.Position) <= 49f)
            {
                threats++;
            }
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
}
