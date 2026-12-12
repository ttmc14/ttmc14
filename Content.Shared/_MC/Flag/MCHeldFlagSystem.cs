using Content.Shared._RMC14.Marines;
using Content.Shared._RMC14.Marines.Orders;
using Content.Shared._RMC14.Weapons.Ranged.IFF;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Flag;

public sealed class MCHeldFlagSystem : EntitySystem
{
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedMarineOrdersSystem _marineOrders = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly EntityLookupSystem _entityLookup = default!;
    [Dependency] private readonly GunIFFSystem _gunIFF = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<MCFlagComponent, MCHeldFlagComponent>();
        while (query.MoveNext(out var uid, out var flag, out var held))
        {
            if (flag.Mode != FlagMode.Item)
                continue;

            if (!IsHeldByAnyone(uid))
                continue;

            var coords = _transform.GetMoverCoordinates(uid);
            foreach (var entity in _entityLookup.GetEntitiesInRange<MarineComponent>(coords, held.Range))
            {
                if (_mobState.IsDead(entity))
                    continue;

                if (!IsInSameFaction(uid, entity))
                    continue;

                if (held.ApplyFocus)
                    _marineOrders.AddOrder<FocusOrderComponent>(entity, held.Strength, held.Duration);
                if (held.ApplyHold)
                    _marineOrders.AddOrder<HoldOrderComponent>(entity, held.Strength, held.Duration);
                if (held.ApplyMove)
                    _marineOrders.AddOrder<MoveOrderComponent>(entity, held.Strength, held.Duration);
            }
        }
    }

    private bool IsHeldByAnyone(EntityUid flag)
    {
        if (!TryComp(flag, out TransformComponent? xform))
            return false;

        if (xform.ParentUid == EntityUid.Invalid)
            return false;

        if (!HasComp<HandsComponent>(xform.ParentUid))
            return false;

        return _hands.IsHolding(xform.ParentUid, flag);
    }

    private bool IsInSameFaction(EntityUid flag, EntityUid target)
    {
        var factions = new HashSet<EntProtoId<IFFFactionComponent>>();
        if (!_gunIFF.TryGetFactions(flag, factions))
            return false;

        foreach (var faction in factions)
        {
            if (_gunIFF.IsInFaction(target, faction))
                return true;
        }

        return false;
    }
}
