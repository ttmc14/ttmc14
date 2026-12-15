using System.Numerics;
using Content.IntegrationTests.Pair;
using Content.Shared._MC.Xeno.Spit;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests;

[TestFixture]
public sealed class MCRazorwireShootingTest
{
    private const int WireBackstopTiles = 3;
    private const int BarricadeBackstopTiles = 2;
    private const int NearBulletRangeTiles = 2;
    private const int FarBulletRangeTiles = 4;
    private const int NearSpitRangeTiles = 1;
    private const int FarSpitRangeTiles = 6;
    private const float SpitSpeed = 20f;
    private const float ExpectedRazorwireHitChance = 0.05f;
    private const float WireShotTravelSeconds = 0.4f;
    private const float BarricadeShotTravelSeconds = 0.6f;
    private static readonly Vector2 TileCenterOffset = new(0.5f);

    private const string Prototypes = """
        - type: entity
          id: MCTestRazorwirePistol
          components:
          - type: Gun
            projectileSpeed: 20
            minAngle: 0
            maxAngle: 0

        - type: entity
          parent: MCRazorwireDeployed
          id: MCTestRazorwirePassThrough
          components:
          - type: RequireProjectileTarget
            untargetedHitChance: 0

        - type: entity
          parent: MCRazorwireDeployed
          id: MCTestRazorwireIntercept
          components:
          - type: RequireProjectileTarget
            untargetedHitChance: 1

        - type: entity
          parent: MCBarricadeMetalFolding
          id: MCTestOpenBarricade
          components:
          - type: Door
            state: Open

        - type: entity
          parent: MCBarricadeMetal
          id: MCTestBarricadeWithLongClearance
          components:
          - type: MCProjectileCover
            bulletClearanceTiles: 4

        - type: entity
          id: MCTestRazorwireBackstop
          components:
          - type: Transform
            anchored: true
          - type: Physics
            bodyType: Static
          - type: Fixtures
            fixtures:
              target:
                shape: !type:PhysShapeAabb
                  bounds: "-0.4,-0.4,0.4,0.4"
                layer:
                - BulletImpassable
          - type: Damageable
            damageContainer: MCStructural
        """;

    [Test]
    public async Task DirectShotsHitRazorwireAndPassingShotsUseItsInterceptChance()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            NoLoadTestPrototypes = true,
        });
        await pair.LoadPrototypes([Prototypes]);

        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var server = pair.Server;
        var entities = server.EntMan;
        var maps = server.System<SharedMapSystem>();
        var guns = server.System<SharedGunSystem>();
        var origin = map.GridCoords.Offset(TileCenterOffset);
        var wireTile = origin.Offset(Vector2.UnitX);
        var backstopTile = origin.Offset(Vector2.UnitX * WireBackstopTiles);
        EntityUid shooter = default;
        EntityUid gun = default;
        EntityUid wire = default;
        EntityUid backstop = default;
        float backstopDamage = default;

        await server.WaitAssertion(() =>
        {
            for (var x = 1; x <= WireBackstopTiles; x++)
                maps.SetTile(map.Grid, Vector2i.Right * x, map.Tile.Tile);

            var original = entities.SpawnEntity("MCRazorwireDeployed", wireTile);
            Assert.That(entities.GetComponent<RequireProjectileTargetComponent>(original).UntargetedHitChance,
                Is.EqualTo(ExpectedRazorwireHitChance));
            entities.DeleteEntity(original);

            wire = entities.SpawnEntity("MCTestRazorwirePassThrough", wireTile);
            backstop = entities.SpawnEntity("MCTestRazorwireBackstop", backstopTile);
            shooter = entities.SpawnEntity("MCMobHuman", origin);
            gun = entities.SpawnEntity("MCTestRazorwirePistol", origin);
        });

        await server.WaitAssertion(() => Fire(backstopTile, backstop));
        await pair.RunSeconds(WireShotTravelSeconds);
        await server.WaitAssertion(() =>
        {
            Assert.That(GetDamage(wire), Is.Zero);
            backstopDamage = GetDamage(backstop);
            Assert.That(backstopDamage, Is.Positive);
            Fire(wireTile, wire);
        });

        await pair.RunSeconds(WireShotTravelSeconds);
        await server.WaitAssertion(() =>
        {
            Assert.That(GetDamage(wire), Is.Positive);
            Assert.That(GetDamage(backstop), Is.EqualTo(backstopDamage));
            entities.DeleteEntity(wire);
            wire = entities.SpawnEntity("MCTestRazorwireIntercept", wireTile);
            Fire(backstopTile, backstop);
        });

        await pair.RunSeconds(WireShotTravelSeconds);
        await server.WaitAssertion(() =>
        {
            Assert.That(GetDamage(wire), Is.Positive);
            Assert.That(GetDamage(backstop), Is.EqualTo(backstopDamage));
        });

        await server.WaitPost(() => maps.DeleteMap(map.MapId));
        await pair.CleanReturnAsync();

        float GetDamage(EntityUid uid) => entities.GetComponent<DamageableComponent>(uid).TotalDamage.Float();

        void Fire(EntityCoordinates aim, EntityUid target)
        {
            var component = entities.GetComponent<GunComponent>(gun);
            var cartridge = entities.SpawnEntity("MCCartridgePistolP23", origin);
#pragma warning disable RA0002 // Supply the same target as a gun input request before simulating the shot.
            component.Target = target;
#pragma warning restore RA0002
            var shots = guns.Shoot(gun, component, [(cartridge, guns.EnsureShootable(cartridge))],
                origin, aim, out _, shooter);
            Assert.That(shots?.Count, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task BarricadesInterceptBulletsAndSpitBasedOnDirectionRangeAndTarget()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { NoLoadTestPrototypes = true });
        await pair.LoadPrototypes([Prototypes]);

        await CheckBarricadeShot(pair, fromBehind: false, close: false, direct: false, spit: false, hitsCover: true);
        await CheckBarricadeShot(pair, fromBehind: true, close: false, direct: false, spit: false, hitsCover: false);
        await CheckBarricadeShot(pair, fromBehind: false, close: true, direct: false, spit: false, hitsCover: false);
        await CheckBarricadeShot(pair, fromBehind: true, close: true, direct: true, spit: false, hitsCover: true);
        await CheckBarricadeShot(pair, fromBehind: false, close: false, direct: false, spit: true, hitsCover: true);
        await CheckBarricadeShot(pair, fromBehind: false, close: true, direct: false, spit: true, hitsCover: false);
        await CheckBarricadeShot(pair, fromBehind: true, close: true, direct: true, spit: true, hitsCover: true);
        await CheckBarricadeShot(pair, fromBehind: false, close: false, direct: false, spit: false, hitsCover: false,
            "MCTestBarricadeWithLongClearance");

        foreach (var prototype in new[] { "MCBarricadePlasteel", "MCBarricadeMetalFolding" })
        {
            await CheckBarricadeShot(pair, fromBehind: false, close: false, direct: true, spit: false, hitsCover: true,
                prototype);
        }

        await CheckBarricadeShot(pair, fromBehind: false, close: false, direct: true, spit: false, hitsCover: false,
            "MCTestOpenBarricade");
        await CheckBarricadeShot(pair, fromBehind: false, close: false, direct: true, spit: false, hitsCover: false,
            "CMBarricadeMetal");
        await pair.CleanReturnAsync();
    }

    private static async Task CheckBarricadeShot(
        TestPair pair,
        bool fromBehind,
        bool close,
        bool direct,
        bool spit,
        bool hitsCover,
        string prototype = "MCBarricadeMetal")
    {
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var server = pair.Server;
        var entities = server.EntMan;
        var maps = server.System<SharedMapSystem>();
        var guns = server.System<SharedGunSystem>();
        var transform = server.System<SharedTransformSystem>();
        var step = fromBehind ? -Vector2.UnitY : Vector2.UnitY;
        const int barricadeTileIndex = FarSpitRangeTiles;
        const int laneEndTile = barricadeTileIndex + FarSpitRangeTiles;
        var barricadeTile = map.GridCoords.Offset(TileCenterOffset + Vector2.UnitY * barricadeTileIndex);
        var nearRange = spit ? NearSpitRangeTiles : NearBulletRangeTiles;
        var farRange = spit ? FarSpitRangeTiles : FarBulletRangeTiles;
        var distance = close ? nearRange : farRange;
        var origin = barricadeTile.Offset(-step * distance);
        var backstopTile = barricadeTile.Offset(step * BarricadeBackstopTiles);
        EntityUid barricade = default;
        EntityUid backstop = default;
        EntityUid shot = default;

        await server.WaitAssertion(() =>
        {
            for (var y = 1; y <= laneEndTile; y++)
                maps.SetTile(map.Grid, Vector2i.Up * y, map.Tile.Tile);

            barricade = entities.SpawnEntity(prototype, barricadeTile);
            backstop = entities.SpawnEntity("MCTestRazorwireBackstop", backstopTile);
            var aim = direct ? barricadeTile : backstopTile;
            var target = direct ? barricade : backstop;
            var shooter = entities.SpawnEntity(spit ? "MCXenoSpitter" : "MCMobHuman", origin);
            if (spit)
            {
                var spits = server.System<MCSharedXenoSpitSystem>();
                var shots = spits.Shoot(shooter, transform.ToMapCoordinates(origin), transform.ToMapCoordinates(aim),
                    "MCXenoSpitSpitter", shots: 1, deviation: Angle.Zero, speed: SpitSpeed, target: target);
                Assert.That(shots, Has.Length.EqualTo(1));
                shot = shots[0];
                return;
            }

            var gun = entities.SpawnEntity("MCTestRazorwirePistol", origin);
            var component = entities.GetComponent<GunComponent>(gun);
            var cartridge = entities.SpawnEntity("MCCartridgePistolP23", origin);
#pragma warning disable RA0002 // Supply the same target as a gun input request before simulating the shot.
            component.Target = target;
#pragma warning restore RA0002
            var bullets = guns.Shoot(gun, component, [(cartridge, guns.EnsureShootable(cartridge))],
                origin, aim, out _, shooter);
            Assert.That(bullets?.Count, Is.EqualTo(1));
            shot = bullets![0];
        });

        await pair.RunSeconds(BarricadeShotTravelSeconds);
        await server.WaitAssertion(() =>
        {
            var barricadeDamage = entities.GetComponent<DamageableComponent>(barricade).TotalDamage.Float();
            var backstopDamage = entities.GetComponent<DamageableComponent>(backstop).TotalDamage.Float();
            var position = entities.EntityExists(shot) ? transform.GetMapCoordinates(shot).ToString() : "deleted";
            var description = $"{prototype}, rear: {fromBehind}, distance: {distance}, direct: {direct}, " +
                              $"spit: {spit}, projectile: {position}";
            Assert.That(barricadeDamage, hitsCover ? Is.Positive : Is.Zero, description);
            Assert.That(backstopDamage, hitsCover ? Is.Zero : Is.Positive, description);
        });

        await server.WaitPost(() => maps.DeleteMap(map.MapId));
    }
}
