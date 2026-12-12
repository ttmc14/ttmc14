using Content.Server.Administration.Managers;
using Content.Shared._MC.Xeno.Hive.Planning;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared.Administration;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._MC.Xeno.Hive.Planning;

[ByRefEvent]
public readonly record struct MCHiveSurveyedEvent(IReadOnlySet<(EntityUid Hive, EntityUid Grid)> Bases);

public sealed class MCHivePreviewSystem : EntitySystem
{
    [Dependency] private readonly MCSharedXenoHiveSystem _hives = null!;
    [Dependency] private readonly MCHiveBasePreviewSystem _preview = null!;
    [Dependency] private readonly MCHivePlanningSystem _planning = null!;
    [Dependency] private readonly IAdminManager _admins = null!;

    private readonly HashSet<ICommonSession> _debuggers = [];

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCHiveSurveyedEvent>(OnSurveyed);
        SubscribeLocalEvent<PlayerDetachedEvent>(OnDetached);
    }

    /// <summary>
    /// Toggles the full layout overlay for the session's current observer.
    /// </summary>
    public bool Toggle(ICommonSession session)
    {
        if (_debuggers.Add(session))
            return true;

        _debuggers.Remove(session);
        if (session.AttachedEntity is { } uid)
        {
            RemComp<MCHiveBasePreviewComponent>(uid);
        }

        return false;
    }

    private void OnDetached(PlayerDetachedEvent ev)
    {
        _debuggers.Remove(ev.Player);
        RemComp<MCHiveBasePreviewComponent>(ev.Entity);
    }

    private void OnSurveyed(ref MCHiveSurveyedEvent args)
    {
        var players = EntityQueryEnumerator<ActorComponent>();
        while (players.MoveNext(out var uid, out var actor))
        {
            var observer = Transform(uid);
            var debug = _debuggers.Contains(actor.PlayerSession) &&
                _admins.HasAdminFlag(actor.PlayerSession, AdminFlags.Debug);
            var ownHive = _hives.GetHive(uid)?.Owner;
            if (!debug && ownHive is null)
            {
                RemComp<MCHiveBasePreviewComponent>(uid);
                continue;
            }

            var sites = new Dictionary<NetCoordinates, EntProtoId>();
            foreach (var (hive, grid) in args.Bases)
            {
                if (!debug && (ownHive != hive || observer.GridUid != grid) ||
                    !TryComp<TransformComponent>(grid, out var transform) || observer.MapID != transform.MapID ||
                    !TryComp<MCHivePlanComponent>(hive, out var plan))
                    continue;

                var strategy = _planning.GetStrategy(hive);
                foreach (var (site, order) in debug ? plan.Sites : plan.Pending)
                {
                    if (site.EntityId != grid)
                        continue;

                    sites[GetNetCoordinates(site)] = order switch
                    {
                        MCHiveOrder.BuildWall => strategy.Wall,
                        MCHiveOrder.BuildDoor => strategy.Door,
                        MCHiveOrder.BuildWell => "MCXenoAcidWell",
                        MCHiveOrder.StockJelly => "MCXenoResinJelly",
                        _ => "MCXenoWeedsNode",
                    };
                }
            }

            if (sites.Count > 0)
            {
                _preview.SetSites(uid, sites, debug);
                continue;
            }

            RemComp<MCHiveBasePreviewComponent>(uid);
        }
    }
}
