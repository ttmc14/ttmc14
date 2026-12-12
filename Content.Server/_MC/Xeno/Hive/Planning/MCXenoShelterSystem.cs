using Content.Shared._RMC14.Xenonids.Hive;
using Content.Shared._RMC14.Xenonids.Weeds;
using Robust.Shared.Map;

namespace Content.Server._MC.Xeno.Hive.Planning;

public sealed partial class MCXenoShelterSystem : EntitySystem
{
    [Dependency] private readonly SharedXenoWeedsSystem _weeds = null!;
    [Dependency] private readonly SharedXenoHiveSystem _hive = null!;

    /// <summary>
    /// Finds shelter on weeds belonging to the agent's hive. Unaffiliated xenos can shelter on unclaimed weeds.
    /// </summary>
    public bool IsShelter(EntityUid agent, EntityCoordinates coordinates)
    {
        return _weeds.GetWeedsOnFloor(coordinates) is { } weed && CanShelterOn(agent, weed);
    }

    /// <summary>
    /// Checks the affiliation of a potential resting site.
    /// </summary>
    public bool CanShelterOn(EntityUid agent, EntityUid weed)
    {
        return _hive.GetHive(agent)?.Owner == _hive.GetHive(weed)?.Owner;
    }
}
