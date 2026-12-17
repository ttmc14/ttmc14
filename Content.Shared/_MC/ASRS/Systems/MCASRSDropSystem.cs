using Content.Shared._MC.ASRS.Components;
using Content.Shared._MC.Damage;
using Content.Shared.Storage.Components;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._MC.ASRS.Systems;

public sealed class MCASRSDropSystem : EntitySystem
{
    private static readonly TimeSpan WarningDuration = TimeSpan.FromSeconds(2);
    private static readonly EntProtoId DefaultCrateId = "MCCrate";
    private static readonly EntProtoId DefaultLandingEffectId = "RMCEffectAlert";
    private static readonly EntProtoId DropAnimation = "MCEffectASRSCrateDescent";

    [Dependency] private readonly IPrototypeManager _prototypes = null!;

    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly INetManager _net = null!;

    [Dependency] private readonly SharedEntityStorageSystem _entityStorage = default!;
    [Dependency] private readonly EntityLookupSystem _entityLookup = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly SharedMapSystem _map = null!;

    [Dependency] private readonly MCDamageableSystem _mcDamageable = null!;
    [Dependency] private readonly MCSupplyLandingParticleSystem _landingParticles = null!;

    private int _tempMapOffset;
    private MapId? _tempMap;

    public int CrateCapacity => ((SharedEntityStorageComponent) _prototypes.Index(DefaultCrateId).Components["EntityStorage"].Component).Capacity;

    private MapId TempMap => EnsureMap();

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCASRSDroppedComponent, ComponentShutdown>(OnDropShutdown);
    }

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<MCASRSDroppedComponent>();
        while (query.MoveNext(out var uid, out var component))
        {
            var remaining = component.DropTime - _timing.CurTime;
            if (remaining > MCASRSDropAnimationComponent.Duration)
                continue;

            var target = component.TargetCoordinates;
            if (!target.IsValid(EntityManager) || TerminatingOrDeleted(target.EntityId))
            {
                QueueDel(uid);
                continue;
            }

            if (remaining > TimeSpan.Zero)
            {
                UpdateDescent(component);
                continue;
            }

            foreach (var intersecting in _entityLookup.GetEntitiesInRange(target, 0.33f))
            {
                _mcDamageable.AdjustBruteLoss(intersecting, 1_000_000);
            }

            _transform.SetCoordinates(uid, target);
            _landingParticles.PlayLanding(target);
            RemComp<MCASRSDroppedComponent>(uid);
        }
    }

    private void UpdateDescent(MCASRSDroppedComponent drop)
    {
        var target = drop.TargetCoordinates;
        if (Transform(target.EntityId).MapUid is not { } map)
            return;

        // Use the map's sprite tree so the airborne crate can be drawn beyond the landing grid's bounds.
        var coordinates = _transform.ToCoordinates(map, _transform.ToMapCoordinates(target));
        if (drop.DescentUid is { } visual && TryComp<TransformComponent>(visual, out var transform))
        {
            if (transform.Coordinates != coordinates)
            {
                _transform.SetCoordinates(visual, coordinates);
            }

            return;
        }

        var uid = SpawnAttachedTo(DropAnimation, coordinates);
        var animation = Comp<MCASRSDropAnimationComponent>(uid);
        animation.LandingTime = drop.DropTime;
        Dirty(uid, animation);
        drop.DescentUid = uid;
    }

    private void OnDropShutdown(Entity<MCASRSDroppedComponent> drop, ref ComponentShutdown args)
    {
        if (_net.IsClient)
            return;

        TryQueueDel(drop.Comp.EffectUid);
        TryQueueDel(drop.Comp.DescentUid);
    }

    public void Drop(MCASRSRequest request, EntityUid beaconUid)
    {
        Drop(request, _transform.GetMoverCoordinates(beaconUid));
    }

    public void Drop(MCASRSRequest request, EntityCoordinates coordinates)
    {
        if (_net.IsClient)
            return;

        var create = SpawnCrate(request);
        create.Comp.TargetCoordinates = coordinates;
        create.Comp.EffectUid = SpawnAttachedTo(DefaultLandingEffectId, coordinates);
        create.Comp.DropTime = _timing.CurTime + WarningDuration + MCASRSDropAnimationComponent.Duration;
        Dirty(create);
    }

    private Entity<MCASRSDroppedComponent> SpawnCrate(MCASRSRequest request)
    {
        var uid = Spawn(DefaultCrateId, new MapCoordinates(_tempMapOffset++, 0, TempMap));
        FillCrate(uid, request);
        return (uid, EnsureComp<MCASRSDroppedComponent>(uid));
    }

    private MapId EnsureMap()
    {
        var map = _tempMap;
        if (map.HasValue && _map.MapExists(map))
            return map.Value;

        _map.CreateMap(out var newMap);
        _tempMap = newMap;

        return newMap;
    }

    private void FillCrate(EntityUid uid, MCASRSRequest request)
    {
        var coordinates = Transform(uid).Coordinates;
        foreach (var (entry, count) in request.Contents)
        {
            for (var i = 0; i < count; i++)
            {
                foreach (var itemId in entry.Entities)
                {
                    var ent = Spawn(itemId, coordinates);
                    if (_entityStorage.Insert(ent, uid))
                        continue;

                    Log.Error($"Tried to StorageFill {itemId} inside {ToPrettyString(uid)} but can't.");
                    Del(ent);
                }
            }
        }
    }
}
