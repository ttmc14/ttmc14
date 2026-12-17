using Content.Server.NPC.Components;
using Content.Shared.NPC;
using Content.Shared._MC.AI.Modules;
using Content.Shared._RMC14.Entrenching;
using Robust.Shared.Map.Components;

namespace Content.Server._MC.AI.Sensors;

public sealed partial class MCAISensorNearestBarricade : MCAISensorNearestComponent<MCAISensorNearestBarricade>
{
    [DataField]
    public bool BlockingRoute;

    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.05f);
}

public sealed partial class MCAISensorNearestBarricadeSystem :
    MCAISensorNearestWithComponentSystem<MCAISensorNearestBarricade, BarricadeComponent>
{
    [Dependency] private readonly SharedMapSystem _maps = null!;

    protected override bool IsCandidate(EntityUid agent, EntityUid candidate, MCAISensorNearestBarricade sensor)
    {
        if (!sensor.BlockingRoute)
            return true;

        if (!TryComp<NPCSteeringComponent>(agent, out var steering) || !steering.BreachingPath ||
            !steering.CurrentPath.TryPeek(out var next) || !next.IsValid() ||
            (next.Data.Flags & PathfindingBreadcrumbFlag.Barricade) == 0 ||
            Transform(candidate).GridUid != next.GraphUid || !TryComp<MapGridComponent>(next.GraphUid, out var grid))
            return false;

        return _maps.TileIndicesFor(next.GraphUid, grid, next.Coordinates) ==
               _maps.TileIndicesFor(next.GraphUid, grid, Transform(candidate).Coordinates);
    }
}
