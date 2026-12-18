using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Content.Shared._MC.Weapons.Ordnance;
using Content.Shared._RMC14.Areas;
using Content.Shared._RMC14.Atmos;
using Content.Shared._RMC14.Mortar;
using Content.Shared._RMC14.Rules;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests._MC.Artillery;

public sealed class MCArtilleryFiringTest
{
    /// <summary>
    /// Exercises deployment, aiming, loading and impact through ordinary server interactions.
    /// </summary>
    [Test]
    public async Task AllWeaponsFireAndConcurrentRocketSalvosRespectCooldown()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });

        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap(tile: "CMFloorOffice");
        var hands = server.System<SharedHandsSystem>();
        var rate = server.Timing.TickRate;
        static Vector2i Aim(string id) => id switch
        {
            "MCMortarKit" => new Vector2i(31, 4),
            "MCHowitzer" => new Vector2i(31, 32),
            _ => new Vector2i(32, 18),
        };

        var guns = new List<(EntityUid Gun, EntityUid User, string Id, string Ammo, int Count)>();
        var launched = new List<EntityUid>();
        var reserve = new List<EntityUid>();
        var owners = new Dictionary<EntityUid, EntityUid>();
        const int batteries = 4;
        const int salvo = 16;

        await server.WaitAssertion(() =>
        {
            var maps = server.System<SharedMapSystem>();
            var areas = server.System<AreaSystem>();
            var grid = entities.EnsureComponent<AreaGridComponent>(map.Grid);
            entities.EnsureComponent<RMCPlanetComponent>(map.MapUid);
            for (var x = 0; x < 46; x++)
            {
                for (var y = 0; y < 38; y++)
                {
                    var index = new Vector2i(x, y);
                    maps.SetTile(map.Grid, index, map.Tile.Tile);
                    areas.ReplaceArea(grid, index, "MCAreaLava");
                }
            }

            void Deploy(string id, string ammo, int count)
            {
                var origin = new EntityCoordinates(map.Grid, 2.5f, 3.5f + guns.Count * 4);
                var user = entities.SpawnAtPosition("MCMobHuman", origin);
                var gun = entities.SpawnAtPosition(id, origin);
                Assert.That(hands.TryPickupAnyHand(user, gun), Is.True, id);
                entities.EventBus.RaiseLocalEvent(gun, new UseInHandEvent(user), true);
                guns.Add((gun, user, id, ammo, count));
            }

            Deploy("MCMortarKit", "MCMortarShellFlare", 1);
            Deploy("MCMortarKnee", "MCMortarKneeHE", 1);
            Deploy("MCMortarDouble", "MCMortarShellHE", 2);
            Deploy("MCHowitzer", "MCHowitzerIncendiary", 1);
            for (var i = 0; i < batteries; i++)
            {
                Deploy("MCMLRS", "MCMLRSRocket", salvo * 2);
            }
        });

        await pair.RunTicksSync(rate + 5);
        await server.WaitAssertion(() =>
        {
            var offset = entities.GetComponent<RMCPlanetComponent>(map.MapUid).Offset;
            foreach (var (gun, user, id, _, _) in guns)
            {
                Assert.That(entities.GetComponent<MortarComponent>(gun).Deployed, Is.True, id);
                var target = Aim(id) + offset;
                entities.EventBus.RaiseLocalEvent(gun, new MortarTargetBuiMsg(target)
                {
                    Actor = user,
                    UiKey = MortarUiKey.Key,
                });
            }
        });
        await pair.RunTicksSync(rate + 5);

        await server.WaitAssertion(() =>
        {
            var offset = entities.GetComponent<RMCPlanetComponent>(map.MapUid).Offset;
            foreach (var (gun, _, id, _, _) in guns)
            {
                var mortar = entities.GetComponent<MortarComponent>(gun);
                Assert.That(mortar.Target, Is.EqualTo(Aim(id) + offset), $"Targeting {id}");
                var impact = mortar.Target - offset + mortar.Offset;
                var coords = new EntityCoordinates(map.Grid, impact.X, impact.Y);
                Assert.That(server.System<AreaSystem>().CanMortarFire(coords), Is.True, $"Target area {id}");
            }
        });

        for (var n = 0; n < salvo * 2; n++)
        {
            await server.WaitAssertion(() =>
            {
                foreach (var (gun, user, id, ammo, count) in guns)
                {
                    if (n >= count || id == "MCMortarKit")
                        continue;

                    var shell = Load(gun, user, ammo);
                    (n < salvo ? launched : reserve).Add(shell);
                }
            });
            await pair.RunTicksSync(n < 2 ? 2 * rate + 4 : rate / 4 + 4);
        }

        EntityUid Load(EntityUid gun, EntityUid user, string ammo)
        {
            var position = entities.GetComponent<TransformComponent>(user).Coordinates;
            var shell = entities.SpawnAtPosition(ammo, position);
            Assert.That(hands.TryPickupAnyHand(user, shell), Is.True, ammo);
            var interaction = new InteractUsingEvent(user, shell, gun, position);
            entities.EventBus.RaiseLocalEvent(gun, interaction, true);
            Assert.That(interaction.Handled, Is.True, ammo);
            owners.Add(shell, gun);
            return shell;
        }

        await server.WaitAssertion(() =>
        {
            foreach (var round in launched.Concat(reserve))
            {
                Assert.That(entities.HasComponent<ActiveMortarShellComponent>(round), Is.False);
                Assert.That(entities.GetComponent<TransformComponent>(round).ParentUid,
                    Is.EqualTo(owners[round]), $"Chambering {round}");
            }

            Assert.That(reserve, Has.Count.EqualTo(batteries * salvo));
        });

        var baseline = Stopwatch.StartNew();
        await pair.RunTicksSync(5 * rate);
        baseline.Stop();
        await server.WaitAssertion(() =>
        {
            launched.Add(Load(guns[0].Gun, guns[0].User, guns[0].Ammo));
        });

        await pair.RunTicksSync(rate * 3 / 4 + 3);
        var timer = Stopwatch.StartNew();
        await server.WaitAssertion(() =>
        {
            foreach (var (gun, user, id, _, _) in guns)
            {
                if (id == "MCMortarKit")
                    continue;

                for (var attempt = 0; attempt < 2; attempt++)
                {
                    entities.EventBus.RaiseLocalEvent(gun, new MortarFireMsg
                    {
                        Actor = user,
                        UiKey = MortarUiKey.Key,
                    });
                }
            }

            foreach (var (gun, _, id, _, _) in guns)
            {
                var mortar = entities.GetComponent<MortarComponent>(gun);
                var active = launched.Count(uid => owners[uid] == gun &&
                    entities.HasComponent<ActiveMortarShellComponent>(uid));
                TestContext.Out.WriteLine($"{id} {gun} launched {active}, target {mortar.Target}, " +
                    $"offset {mortar.Offset}, fired at {mortar.LastFiredAt}");
            }

            Assert.That(launched, Has.Count.EqualTo(batteries * salvo + 5));
            foreach (var round in launched)
            {
                Assert.That(entities.HasComponent<ActiveMortarShellComponent>(round), Is.True,
                    $"Launch {round} from {owners[round]}");
                Assert.That(entities.HasComponent<MCParticleFlightComponent>(round), Is.True, $"Flight {round}");
            }

            Assert.That(reserve.Any(uid => entities.HasComponent<ActiveMortarShellComponent>(uid)), Is.False);
        });
        var launchMs = timer.Elapsed.TotalMilliseconds;
        var ticks = new double[5 * rate];
        for (var i = 0; i < ticks.Length; i++)
        {
            var start = Stopwatch.GetTimestamp();
            await pair.RunTicksSync(1);
            ticks[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        timer.Stop();
        Array.Sort(ticks);
        TestContext.Out.WriteLine($"Idle {ticks.Length} ticks: {baseline.Elapsed.TotalMilliseconds:F1} ms, " +
            $"loaded p95: {ticks[(int) (ticks.Length * 0.95)]:F2} ms, max: {ticks[^1]:F2} ms");
        TestContext.Out.WriteLine($"Concurrent shots: {launched.Count}, launch: {launchMs:F1} ms, " +
            $"launch and {5 * rate} simulation ticks: {timer.Elapsed.TotalMilliseconds:F1} ms");

        await server.WaitAssertion(() =>
        {
            Assert.That(launched.Any(uid => entities.EntityExists(uid)), Is.False, "Round remained after impact");
            Assert.That(reserve.All(uid => entities.EntityExists(uid)), Is.True, "Cooldown consumed reserve rounds");
            Assert.That(entities.AllEntities<ActiveMortarShellComponent>(), Is.Empty);
            Assert.That(entities.AllEntities<MCParticleFlightComponent>(), Is.Empty);
            Assert.That(entities.AllEntities<MortarCameraComponent>(), Is.Not.Empty);
            Assert.That(entities.AllEntities<TileFireComponent>().Any(fire =>
                entities.GetComponent<MetaDataComponent>(fire.Owner).EntityPrototype?.ID == "MCFireMortar"), Is.True);
            entities.DeleteEntity(map.MapUid);
        });
        await pair.CleanReturnAsync();
    }
}
