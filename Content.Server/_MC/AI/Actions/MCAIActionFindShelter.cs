using System.Numerics;
using Content.Server._MC.AI.Sensors.Xeno;
using Content.Server._MC.Xeno.Hive.Planning;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Robust.Shared.Map;
using Robust.Shared.Timing;
using static Content.Server._MC.AI.Sensors.Xeno.MCAISensorXenoSurvivalSystem;

namespace Content.Server._MC.AI.Actions;

/// <summary>
/// Selects a reachable destination for the retreat or recovery plan.
/// </summary>
public sealed partial class MCAIActionFindShelter : MCAIAction<MCAIActionFindShelter>
{
    [DataField]
    public bool Retreat;

    [ViewVariables]
    public TimeSpan RetryAt;
}

public sealed class MCAIActionFindShelterSystem : MCAIActionSystem<MCAIActionFindShelter>
{
    [Dependency] private readonly MCAIXenoPerceptionSystem _perception = null!;
    [Dependency] private readonly MCXenoShelterSystem _shelter = null!;
    [Dependency] private readonly MCHivePlanningSystem _planning = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hives = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly IGameTiming _timing = null!;

    protected override bool OnCanExecute(Entity<MCAIAgentComponent> entity, MCAIActionFindShelter action)
    {
        return action.RetryAt <= _timing.CurTime && HasComp<MCAIXenoPerceptionComponent>(entity);
    }

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity,
        MCAIActionFindShelter action, float frameTime)
    {
        if (Transform(entity).GridUid is not { } grid ||
            !TryComp<MCAIXenoPerceptionComponent>(entity, out var perception))
            return MCAIActionStatus.Failed;

        var current = _transform.WithEntityId(Transform(entity).Coordinates, grid);
        var observer = (entity.Owner, perception);
        var contacts = _perception.Observe(observer, current);
        var danger = _perception.GetRetreatDanger(observer, current);
        var memory = entity.Comp.Memory;
        var key = action.Retreat ? RetreatSite : RecoverySite;
        EntityCoordinates? old = memory.ContainerTryGet<EntityCoordinates>(key, out var previous) ? previous : null;
        var recovery = _shelter.FindRecoverySite(entity, current, contacts, danger, old);
        var destination = recovery;
        if (action.Retreat)
        {
            var escape = _shelter.FindEscapeSite(entity, current, contacts, danger, old);
            if (escape is { } clear && (recovery is null ||
                Vector2.DistanceSquared(clear.Position, recovery.Value.Position) > 9f))
            {
                destination = clear;
            }

            var hive = _hives.GetHive(entity.Owner)?.Owner ?? entity.Owner;
            if (destination is null && _planning.GetBaseCenter(hive, grid) is { } center &&
                !Ai.RecentlyUnreachable(entity, center) && _shelter.IsSafeForMovement(center))
            {
                destination = center;
            }
        }

        if (destination is not { } site)
        {
            action.RetryAt = _timing.CurTime + TimeSpan.FromSeconds(1);
            return MCAIActionStatus.Failed;
        }

        memory.ContainerSet(key, site);
        memory.StateSet(action.Retreat ? RetreatSiteFound : RecoverySiteFound, true);
        memory.ContainerSet(ShelterCheckedUntil, _timing.CurTime + TimeSpan.FromSeconds(2));
        if (danger is { } threat)
        {
            memory.ContainerSet(ShelterThreat, threat);
        }
        else
        {
            memory.ContainerRemove<EntityCoordinates>(ShelterThreat);
        }

        return MCAIActionStatus.Finished;
    }
}
