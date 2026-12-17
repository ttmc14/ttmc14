using Content.Server.Administration.Managers;
using Content.Shared._MC.Xeno.Hive.Planning;
using Content.Shared.Administration;
using Prometheus;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Content.Server._MC.Xeno.Hive.Planning;

[ByRefEvent]
public readonly record struct MCHiveSurveyedEvent(IReadOnlySet<(EntityUid Hive, EntityUid Grid)> Bases);

public sealed class MCHivePreviewSystem : EntitySystem
{
    [Dependency] private readonly MCHiveBasePreviewSystem _preview = null!;
    [Dependency] private readonly MCHivePlanningSystem _planning = null!;
    [Dependency] private readonly IAdminManager _admins = null!;

    [Dependency] private readonly IGameTiming _timing = null!;
    private static readonly Histogram PreviewTime = Metrics.CreateHistogram(
        "mc_hive_ai_preview_seconds", "Simulation time spent refreshing hive observers.");
    private readonly HashSet<ICommonSession> _debuggers = [];
    private readonly Dictionary<MapId, Dictionary<NetCoordinates, EntProtoId>> _previews = [];
    private readonly Dictionary<(EntityUid Hive, EntityUid Grid), MapId> _bases = [];
    private TimeSpan _refreshAt;
    private bool _hasMarkers;

    /// <inheritdoc/>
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
        _refreshAt = TimeSpan.Zero;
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
        _bases.Clear();
        foreach (var key in args.Bases)
        {
            if (TryComp(key.Grid, out TransformComponent? grid))
            {
                _bases.Add(key, grid.MapID);
            }
        }

        _previews.Clear();
        _refreshAt = TimeSpan.Zero;
    }

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        if (_refreshAt > _timing.CurTime || !_hasMarkers && (_bases.Count == 0 || _debuggers.Count == 0))
            return;

        _refreshAt = _timing.CurTime + TimeSpan.FromSeconds(1);
        var start = Stopwatch.GetTimestamp();
        foreach (var (key, map) in _bases)
        {
            if (TerminatingOrDeleted(key.Hive) || !TryComp(key.Grid, out TransformComponent? grid))
            {
                _bases.Remove(key);
                _previews.Clear();
                continue;
            }

            if (map != grid.MapID)
            {
                _bases[key] = grid.MapID;
                _previews.Clear();
            }
        }

        RefreshObservers();
        PreviewTime.Observe(Stopwatch.GetElapsedTime(start).TotalSeconds);
    }

    private void RefreshObservers()
    {
        _hasMarkers = false;
        var players = EntityQueryEnumerator<ActorComponent>();
        while (players.MoveNext(out var uid, out var actor))
        {
            if (!_debuggers.Contains(actor.PlayerSession) ||
                !_admins.HasAdminFlag(actor.PlayerSession, AdminFlags.Debug))
            {
                RemComp<MCHiveBasePreviewComponent>(uid);
                continue;
            }

            var map = Transform(uid).MapID;
            if (!_previews.TryGetValue(map, out var sites))
            {
                sites = [];
                foreach (var ((hive, grid), baseMap) in _bases)
                {
                    if (map != baseMap ||
                        !TryComp<MCHivePlanComponent>(hive, out var plan))
                        continue;

                    var strategy = _planning.GetStrategy(hive);
                    foreach (var (site, order) in plan.Sites)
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
                    _previews.Add(map, sites);
                }
            }

            if (sites.Count > 0)
            {
                _hasMarkers = true;
                if (!TryComp<MCHiveBasePreviewComponent>(uid, out var current) ||
                    !ReferenceEquals(sites, current.Sites))
                {
                    _preview.SetSites(uid, sites);
                }
                continue;
            }

            RemComp<MCHiveBasePreviewComponent>(uid);
        }
    }
}
