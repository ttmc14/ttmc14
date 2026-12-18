using Content.Shared._MC.Xeno.Abilities.Royal;
using Content.Shared._MC.Xeno.Constructions.Silo;
using Content.Shared._MC.Xeno.Hive.Components;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._RMC14.Xenonids.Hive;
using Content.Shared.Administration.Logs;
using Content.Shared.Coordinates;
using Content.Shared.Database;
using Content.Shared.Mind;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Shared._MC.Xeno.Hive.Join;

public sealed class MCXenoHiveJoinSystem : EntitySystem
{
    [Dependency] private readonly ISharedAdminLogManager _adminLog = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly IRobustRandom _random = null!;

    [Dependency] private readonly SharedMindSystem _mind = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly MCXenoRoyalCommandSystem _royal = null!;

    public bool JoinBurrowedLarva(ICommonSession session, Entity<MCXenoHiveComponent> hive)
    {
        if (_net.IsClient)
            return false;

        if (hive.Comp.BurrowedLarva <= 0)
            return false;

        var attempt = new MCBeforeJoinBurrowedLarvaEvent(session);
        RaiseLocalEvent(ref attempt);
        if (attempt.Cancelled || !TrySpawn(hive, out var resultUid))
            return false;

        _hive.AddBurrowedLarva((hive, hive), -1);
        _hive.SetHive(resultUid, hive);

        var name = MetaData(resultUid).EntityName;
        var mind = _mind.CreateMind(session.UserId, name);

        _mind.TransferTo(mind, resultUid, ghostCheckOverride: true);
        _adminLog.Add(LogType.RMCBurrowedLarva, $"{session.Name:player} took a burrowed larva from hive {ToPrettyString(hive):hive}.");
        return true;
    }

    private bool TrySpawn(Entity<MCXenoHiveComponent> hive, out EntityUid resultUid)
    {
        resultUid = default;

        if (GetSpawnCoordinates(hive) is not { } coordinates)
            return false;

        resultUid = PredictedSpawnAtPosition(hive.Comp.BurrowedLarvaId, coordinates);
        _transform.AttachToGridOrMap(resultUid);

        return true;
    }

    /// <summary>
    /// Checks whether a burrowed larva can spawn and identifies a temporary royal spawn window.
    /// </summary>
    /// <returns>Whether the hive has a usable larva spawn point.</returns>
    public bool TryGetLarvaSpawnWindow(EntityUid hive, out TimeSpan? royalDeadline)
    {
        royalDeadline = _royal.GetLarvaSpawnPoint(hive)?.Expires;
        return royalDeadline is not null || FindSilos(hive).Count > 0;
    }

    private EntityCoordinates? GetSpawnCoordinates(Entity<MCXenoHiveComponent> hive)
    {
        if (_royal.GetLarvaSpawnPoint(hive) is { } ruler)
            return ruler.Coordinates;

        var silos = FindSilos(hive);
        return silos.Count > 0 ? _random.Pick(silos) : null;
    }

    private List<EntityCoordinates> FindSilos(EntityUid hive)
    {
        var coordinates = new List<EntityCoordinates>();
        var query = EntityQueryEnumerator<MCXenoSiloComponent, HiveMemberComponent>();
        while (query.MoveNext(out var uid, out _, out var member))
        {
            if (member.Hive == hive && !TerminatingOrDeleted(uid))
                coordinates.Add(uid.ToCoordinates());
        }

        return coordinates;
    }
}
