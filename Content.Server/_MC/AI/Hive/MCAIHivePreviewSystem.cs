using Content.Server.Administration.Managers;
using Content.Shared._MC.AI;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared.Administration;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._MC.AI.Hive;

[ByRefEvent]
public readonly record struct MCAIHiveSurveyedEvent(IReadOnlySet<(EntityUid Hive, EntityUid Grid)> Bases);

public sealed class MCAIHivePreviewSystem : EntitySystem
{
    [Dependency] private readonly MCSharedXenoHiveSystem _hives = null!;
    [Dependency] private readonly MCAIBasePreviewSystem _preview = null!;
    [Dependency] private readonly IAdminManager _admins = null!;

    private readonly HashSet<ICommonSession> _debuggers = [];

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCAIHiveSurveyedEvent>(OnSurveyed);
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
            RemComp<MCAIBasePreviewComponent>(uid);
        }

        return false;
    }

    private void OnDetached(PlayerDetachedEvent ev)
    {
        _debuggers.Remove(ev.Player);
        RemComp<MCAIBasePreviewComponent>(ev.Entity);
    }

    private void OnSurveyed(ref MCAIHiveSurveyedEvent args)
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
                RemComp<MCAIBasePreviewComponent>(uid);
                continue;
            }

            var sites = new Dictionary<NetCoordinates, EntProtoId>();
            foreach (var (hive, grid) in args.Bases)
            {
                if (!debug && (ownHive != hive || observer.GridUid != grid) ||
                    !TryComp<TransformComponent>(grid, out var transform) || observer.MapID != transform.MapID ||
                    !TryComp<MCAIHivePlanComponent>(hive, out var plan))
                    continue;

                foreach (var (site, order) in debug ? plan.Sites : plan.Pending)
                {
                    if (site.EntityId != grid)
                        continue;

                    sites[GetNetCoordinates(site)] = order switch
                    {
                        MCAIHiveOrder.BuildWall => "MCWallXenoResinThick",
                        MCAIHiveOrder.BuildDoor => "MCDoorXenoResinThick",
                        MCAIHiveOrder.BuildWell => "MCXenoAcidWell",
                        MCAIHiveOrder.StockJelly => "MCXenoResinJelly",
                        _ => "MCXenoWeedsNode",
                    };
                }
            }

            if (sites.Count > 0)
            {
                _preview.SetSites(uid, sites, debug);
                continue;
            }

            RemComp<MCAIBasePreviewComponent>(uid);
        }
    }
}
