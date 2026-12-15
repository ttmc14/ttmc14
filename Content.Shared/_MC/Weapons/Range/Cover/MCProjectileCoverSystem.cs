using System.Numerics;
using Content.Shared._RMC14.Projectiles;
using Content.Shared._RMC14.Random;
using Content.Shared._RMC14.Weapons.Ranged;
using Content.Shared._RMC14.Weapons.Ranged.IFF;
using Content.Shared._RMC14.Weapons.Ranged.Prediction;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Systems;

namespace Content.Shared._MC.Weapons.Range.Cover;

public sealed class MCProjectileCoverSystem : EntitySystem
{
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    /// <summary>
    /// Determines whether a passing projectile hits cover using its base chance and any directional cover rules.
    /// </summary>
    public bool HitsCover(EntityUid cover, EntityUid projectile, float baseChance)
    {
        var chance = baseChance * MCProjectileCoverComponent.FullHitChancePercent;
        if (TryComp<MCProjectileCoverComponent>(cover, out var directional))
        {
            var front = _transform.GetWorldRotation(cover).ToWorldVec();
            var velocity = _physics.GetMapLinearVelocity(projectile) - _physics.GetMapLinearVelocity(cover);
            if (Vector2.Dot(front, velocity) >= -directional.MinimumApproachSpeed)
                return false;

            chance = GetHitChance((cover, directional), projectile, chance);
        }

        return chance >= MCProjectileCoverComponent.FullHitChancePercent ||
               chance > 0f && GetHitRoll(projectile, cover) < chance;
    }

    private float GetHitChance(Entity<MCProjectileCoverComponent> cover, EntityUid projectile, float chance)
    {
        if (HasComp<MCSniperProjectileComponent>(projectile) ||
            CompOrNull<ProjectileIFFComponent>(projectile) is { Enabled: true, Factions.Count: > 0 })
        {
            chance *= cover.Comp.SniperOrIffInterceptionMultiplier;
        }

        if (CompOrNull<RMCProjectileAccuracyComponent>(projectile) is not { ShotFrom: { } origin } accuracy)
            return chance;

        var distance = GetCoverDistance(origin, cover);
        var clearance = HasComp<RMCBulletComponent>(projectile)
            ? cover.Comp.BulletClearanceTiles
            : cover.Comp.OtherProjectileClearanceTiles;
        if (distance <= clearance)
            return 0f;

        foreach (var threshold in accuracy.Thresholds)
        {
            if (threshold.Buildup || threshold.Falloff <= 0 || distance <= threshold.Range)
                continue;

            chance *= cover.Comp.BeyondAccurateRangeInterceptionMultiplier;
            break;
        }

        var shotAccuracy = accuracy.Accuracy;
        return chance - MathF.Max(0f, shotAccuracy.Float() - cover.Comp.AccuracyPenaltyThreshold);
    }

    private float GetHitRoll(EntityUid projectile, EntityUid cover)
    {
        var targetId = GetNetEntity(cover).Id;
        if (TryComp<RMCProjectileAccuracyComponent>(projectile, out var accuracy))
        {
            const int targetIdBitWidth = 32;
            var seed = (long) accuracy.Tick << targetIdBitWidth | targetId;
            return new Xoshiro128P(accuracy.GunSeed, seed)
                .NextFloat(0f, MCProjectileCoverComponent.FullHitChancePercent);
        }

        var projectileId = CompOrNull<PredictedProjectileServerComponent>(projectile)?.ClientId ??
            (IsClientSide(projectile) ? projectile.Id : GetNetEntity(projectile).Id);
        return new Xoshiro128P(projectileId, targetId).NextFloat(0f, MCProjectileCoverComponent.FullHitChancePercent);
    }

    private float GetCoverDistance(Vector2 origin, EntityUid cover)
    {
        var coverPosition = _transform.GetMapCoordinates(cover);
        var transform = Transform(cover);
        if (transform.GridUid is { } gridUid && TryComp<MapGridComponent>(gridUid, out var grid))
        {
            var coverTile = _map.TileIndicesFor(gridUid, grid, coverPosition);
            var originTile = _map.TileIndicesFor(gridUid, grid, new MapCoordinates(origin, coverPosition.MapId));
            var tiles = coverTile - originTile;
            return Math.Max(Math.Abs(tiles.X), Math.Abs(tiles.Y));
        }

        var delta = coverPosition.Position - origin;
        return MathF.Max(MathF.Abs(delta.X), MathF.Abs(delta.Y));
    }
}
