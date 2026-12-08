using System.Numerics;
using Content.Server._MC.AI.Sensors.Xeno;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._RMC14.Entrenching;
using Content.Shared._RMC14.Xenonids.Construction;
using Content.Shared._RMC14.Xenonids.Weeds;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server._MC.AI.Hive;

public sealed partial class MCAIXenoShelterSystem
{
    private const float RetreatClearance = 18f;
    private const CollisionGroup CoverMask = CollisionGroup.Impassable | CollisionGroup.InteractImpassable;

    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly SharedMapSystem _maps = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly TurfSystem _turf = null!;
    [Dependency] private readonly MCAISystem _ai = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hives = null!;
    [Dependency] private readonly MCAIHiveSystem _planning = null!;

    internal EntityCoordinates? FindRecoverySite(EntityUid uid, EntityCoordinates current,
        IReadOnlyList<MCAIXenoContact> enemies, EntityCoordinates? danger, EntityCoordinates? previous)
    {
        var grid = current.EntityId;
        var position = current.Position;
        var gridComp = Comp<MapGridComponent>(grid);
        var threatened = enemies.Count > 0 || danger is not null;
        if (!threatened && IsShelter(uid, current))
            return _maps.GridTileToLocal(grid, gridComp, _maps.TileIndicesFor(grid, gridComp, current));

        var fortifications = new List<Vector2>();
        if (threatened)
        {
            foreach (var structure in _lookup.GetEntitiesInRange<XenoConstructComponent>(current, 24f,
                         LookupFlags.Static))
            {
                if (Transform(structure).GridUid == grid && CanShelterOn(uid, structure.Owner) &&
                    _turf.IsTileBlocked(grid, _maps.TileIndicesFor(grid, gridComp, Transform(structure).Coordinates),
                        CoverMask, gridComp))
                {
                    fortifications.Add(_transform.WithEntityId(Transform(structure).Coordinates, grid).Position);
                }
            }
        }

        (bool Unfortified, bool Exposed, float Distance) best = (true, true, float.MaxValue);
        EntityCoordinates? result = null;
        if (previous is { } old && old.EntityId == grid && IsShelter(uid, old))
            Consider(old, 0.75f);

        Search(current, 18f);
        if (result is null || threatened && best.Exposed)
        {
            var hive = _hives.GetHive(uid)?.Owner ?? uid;
            if (_planning.GetBaseCenter(hive, grid) is { } center)
                Search(center, 10f);

            if (result is null)
                Search(current, 48f);
        }

        return result;

        void Search(EntityCoordinates origin, float radius)
        {
            var weeds = _lookup.GetEntitiesInRange<XenoWeedsComponent>(origin, radius, LookupFlags.Uncontained);
            foreach (var weed in weeds)
            {
                if (!CanShelterOn(uid, weed.Owner) || Transform(weed).GridUid != grid)
                    continue;

                Consider(_transform.WithEntityId(Transform(weed).Coordinates, grid));
            }
        }

        void Consider(EntityCoordinates site, float distanceWeight = 1f)
        {
            if (_ai.RecentlyUnreachable(uid, site))
                return;

            var distance = Vector2.DistanceSquared(position, site.Position) * distanceWeight;
            if (!threatened && distance >= best.Distance)
                return;

            var covered = threatened;
            if (danger is { } source && !SafeApproach(site.Position, source.Position, null, ref covered))
                return;

            foreach (var contact in enemies)
            {
                if (!SafeApproach(site.Position, contact.Coordinates.Position, contact.Target, ref covered))
                    return;
            }

            var fortified = covered &&
                fortifications.Exists(wall => Vector2.DistanceSquared(wall, site.Position) <= 9f);
            var rank = (!fortified, !covered, distance);
            if (rank.CompareTo(best) >= 0 ||
                _turf.IsTileBlocked(grid, _maps.TileIndicesFor(grid, gridComp, site), MCAISystem.ApproachMask,
                    gridComp))
                return;

            best = rank;
            result = site;
        }

        bool SafeApproach(Vector2 site, Vector2 threat, EntityUid? threatUid, ref bool covered)
        {
            const float clearance = RetreatClearance * RetreatClearance;
            var direction = site - position;
            var lengthSquared = direction.LengthSquared();
            if (lengthSquared >= 0.01f)
            {
                var along = Math.Clamp(Vector2.Dot(threat - position, direction) / lengthSquared, 0f, 1f);
                var nearest = position + along * direction;
                if (Vector2.DistanceSquared(nearest, threat) + 0.01f <
                    Math.Min(clearance, Vector2.DistanceSquared(position, threat)))
                    return false;
            }

            var hasCover = HasCover(grid, threat, site, threatUid);
            covered &= hasCover;
            return hasCover || Vector2.DistanceSquared(site, threat) >= clearance;
        }
    }

    internal EntityCoordinates? FindEscapeSite(EntityUid uid, EntityCoordinates current,
        IReadOnlyList<MCAIXenoContact> enemies, EntityCoordinates? danger, EntityCoordinates? previous)
    {
        var grid = current.EntityId;
        var position = current.Position;
        var gridComp = Comp<MapGridComponent>(grid);
        var best = Score(position);
        EntityCoordinates? result = null;

        if (previous is { } old && old.EntityId == grid)
            Consider(old, 0.25f);

        for (var i = 0; i < 8; i++)
        {
            var direction = new Angle(i * Math.Tau / 8).ToVec();
            for (var step = 1; step <= RetreatClearance; step++)
            {
                var sample = new EntityCoordinates(grid, position + direction * step);
                var index = _maps.TileIndicesFor(grid, gridComp, sample);
                if (_maps.GetTileRef(grid, gridComp, index).Tile.IsEmpty)
                    break;

                var site = _maps.GridTileToLocal(grid, gridComp, index);
                if (!_interaction.InRangeUnobstructed(uid, site, 0f, MCAISystem.ApproachMask))
                    break;

                Consider(site);
            }
        }

        return result;

        void Consider(EntityCoordinates site, float previousBonus = 0f)
        {
            if (_ai.RecentlyUnreachable(uid, site))
                return;

            var score = Score(site.Position) + previousBonus;
            if (score <= best)
                return;

            best = score;
            result = site;
        }

        float Score(Vector2 site)
        {
            var squared = danger is { } source ? Vector2.DistanceSquared(site, source.Position) : float.MaxValue;
            foreach (var enemy in enemies)
            {
                squared = Math.Min(squared, Vector2.DistanceSquared(site, enemy.Coordinates.Position));
            }

            var clearance = MathF.Sqrt(Math.Min(squared, RetreatClearance * RetreatClearance));
            if (squared >= 36f && IsCovered(site))
                clearance = RetreatClearance + 1f;

            return clearance - 0.02f * Vector2.Distance(position, site);
        }

        bool IsCovered(Vector2 site)
        {
            if (danger is { } source && !HasCover(grid, source.Position, site))
                return false;

            foreach (var enemy in enemies)
            {
                if (!HasCover(grid, enemy.Coordinates.Position, site, enemy.Target))
                    return false;
            }

            return true;
        }
    }

    private bool HasCover(EntityUid grid, Vector2 threat, Vector2 site, EntityUid? threatUid = null)
    {
        var from = _transform.ToMapCoordinates(new EntityCoordinates(grid, threat));
        var to = _transform.ToMapCoordinates(new EntityCoordinates(grid, site));
        return !_interaction.InRangeUnobstructed(from, to, 0f, CoverMask,
            uid => uid == threatUid || HasComp<BarricadeComponent>(uid));
    }
}
