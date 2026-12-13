using System.Linq;
using System.Threading;
using Content.Server._MC.AI;
using Content.Server.Explosion.EntitySystems;
using Content.Server.Light.EntitySystems;
using Content.Server.NPC.Components;
using Content.Server.NPC.Pathfinding;
using Content.Server.NPC.Systems;
using Content.Shared.Movement.Components;
using Content.Shared._MC.AI;
using Content.Shared._MC.Engineering.Miners.Components;
using Content.Shared._MC.Xeno.Abilities.Evasion;
using Content.Shared._RMC14.Actions;
using Content.Shared._RMC14.Power;
using Content.Shared._RMC14.Xenonids.Acid;
using Content.Shared._RMC14.Xenonids.Construction;
using Content.Shared.Actions.Components;
using Content.Shared.Damage;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Light.Components;
using Content.Shared.NPC;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests;

[TestFixture]
public sealed class MCXenoNavigationTest
{
    private static PoolSettings Settings => new() { Map = "MCTalos", Dirty = true };

    [Test]
    public async Task CorrosionPolicyRespectsIndestructibleWindowsAndMeleeTime()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid window = default;
        await server.WaitAssertion(() =>
        {
            var maps = server.System<SharedMapSystem>();
            maps.SetTile(map.Grid, new Vector2i(-1, 0), map.Tile.Tile);
            maps.SetTile(map.Grid, new Vector2i(1, 0), map.Tile.Tile);
            var drone = server.EntMan.SpawnEntity("MCXenoDrone", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            window = server.EntMan.SpawnEntity("MCWindowColony", new EntityCoordinates(map.Grid, 1.5f, 0.5f));
            var hull = server.EntMan.SpawnEntity("MCWindowColonyIndestructible",
                new EntityCoordinates(map.Grid, -0.5f, 0.5f));
            var demolition = server.System<MCAIDemolitionSystem>();

            Assert.That(demolition.CanClearConstruction(drone, hull), Is.False);
            Assert.That(demolition.TryUseAcid(drone, window, meleeSeconds: 1f), Is.False);
            Assert.That(demolition.TryUseAcid(drone, window), Is.True);
        });

        await pair.RunTicksSync(150);
        await server.WaitAssertion(() => Assert.That(server.System<SharedXenoAcidSystem>().IsMelted(window), Is.True));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DroneClearsBarricadesAndEvadesGrenades()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid drone = default;
        EntityUid barricade = default;
        EntityUid grenade = default;
        EntityCoordinates grenadeSite = default;

        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -10; x <= 23; x++)
            {
                for (var y = -5; y <= 5; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            drone = server.EntMan.SpawnEntity("MCXenoDroneAI", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            server.EntMan.RemoveComponent<XenoConstructionComponent>(drone);
            barricade = server.EntMan.SpawnEntity("MCBarricadeMetal", new EntityCoordinates(map.Grid, 2.5f, 0.5f));
        });

        var attacked = false;
        for (var i = 0; i < 35 && !attacked; i++)
        {
            await pair.RunTicksSync(5);
            await server.WaitPost(() =>
                attacked = server.EntMan.GetComponent<DamageableComponent>(barricade).TotalDamage > 0);
        }

        Assert.That(attacked, Is.True, "An idle drone should clear an abandoned barricade.");
        await server.WaitPost(() =>
        {
            grenadeSite = server.EntMan.GetComponent<TransformComponent>(drone).Coordinates;
            grenade = server.EntMan.SpawnEntity("MCGrenadeHefaM15", grenadeSite);
            server.System<TriggerSystem>().HandleTimerTrigger(grenade, null, 4f, 10f, null, null);
        });

        var escaped = false;
        for (var i = 0; i < 16 && !escaped; i++)
        {
            await pair.RunTicksSync(5);
            await server.WaitPost(() =>
            {
                var position = server.EntMan.GetComponent<TransformComponent>(drone).Coordinates;
                var memory = server.EntMan.GetComponent<MCAIAgentComponent>(drone).Memory;
                escaped = memory.StateHas("GrenadeDanger") &&
                          position.TryDistance(server.EntMan, grenadeSite, out var distance) && distance > 3f;
            });
        }

        Assert.That(escaped, Is.True, "An armed grenade should interrupt demolition and make the drone move away.");
        await pair.CleanReturnAsync();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task RaiderDisablesDistantInfrastructure(bool mining)
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        EntityUid target = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = 0; x <= 23; x++)
            {
                for (var y = -1; y <= 1; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var hunter = entities.SpawnEntity("MCXenoWarriorAI", origin);
            var site = new EntityCoordinates(map.Grid, 21.5f, 0.5f);
            target = entities.SpawnEntity(mining ? "MCMiner" : "MCGeneratorFusion", site);
            if (!mining)
                return;

            MCXenoHiveAITest.FinishMinerRepair(entities, hunter, target, MCMinerState.Destroyed);
            MCXenoHiveAITest.FinishMinerRepair(entities, hunter, target, MCMinerState.MediumDamage);
            MCXenoHiveAITest.FinishMinerRepair(entities, hunter, target, MCMinerState.SmallDamage);
        });
        await server.WaitAssertion(() => Assert.That(Disabled(), Is.False));

        var disabled = false;
        for (var i = 0; i < 60 && !disabled; i++)
        {
            await pair.RunTicksSync(10);
            await server.WaitPost(() => disabled = Disabled());
        }

        Assert.That(disabled, Is.True);
        await pair.CleanReturnAsync();

        bool Disabled()
        {
            if (mining)
                return entities.GetComponent<MCMinerComponent>(target).State == MCMinerState.SmallDamage;

            var reactor = entities.GetComponent<RMCFusionReactorComponent>(target);
            return !server.System<SharedRMCPowerSystem>().IsReactorRepaired((target, reactor));
        }
    }

    [Test]
    public async Task DefenderBreaksWallMountedApcAndBothKindsOfLights()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid apc = default;
        EntityUid bulb = default;
        EntityUid alwaysPowered = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -1; x <= 9; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
                maps.SetTile(map.Grid, new Vector2i(x, 1), map.Tile.Tile);
                server.EntMan.SpawnEntity("MCWallLvRock", new EntityCoordinates(map.Grid, x + 0.5f, 1.5f));
            }

            server.EntMan.SpawnEntity("MCXenoDefenderAI", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            apc = server.EntMan.SpawnEntity("MCApcAlmayer", new EntityCoordinates(map.Grid, 3.5f, 1.5f));
            var fixture = server.EntMan.SpawnEntity("MCLightFixture", new EntityCoordinates(map.Grid, 5.5f, 1.5f));
            bulb = server.System<PoweredLightSystem>().GetBulb(fixture)!.Value;
            alwaysPowered = server.EntMan.SpawnEntity("MCLightFixtureAlwaysPowered",
                new EntityCoordinates(map.Grid, 7.5f, 1.5f));
        });

        var apcBroken = false;
        var bulbBroken = false;
        var lightOff = false;
        for (var i = 0; i < 65 && !(apcBroken && bulbBroken && lightOff); i++)
        {
            await pair.RunTicksSync(10);
            await server.WaitPost(() =>
            {
                var power = server.System<SharedRMCPowerSystem>();
                apcBroken = !power.CanBreakApc((apc, server.EntMan.GetComponent<RMCApcComponent>(apc)));
                bulbBroken = server.EntMan.GetComponent<LightBulbComponent>(bulb).State == LightBulbState.Broken;
                var lighting = server.System<SharedPointLightSystem>();
                lightOff = lighting.TryGetLight(alwaysPowered, out var light) && !light.Enabled;
            });
        }

        Assert.That(apcBroken, Is.True, "The defender should break the APC from the room side of the wall.");
        Assert.That(bulbBroken, Is.True, "The defender should break the tube inside the light fixture.");
        Assert.That(lightOff, Is.True, "The defender should also disable a light with no replaceable tube.");
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RunnerUsesEvasionWhileClosingOnAHostile()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid runner = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = 1; x < 10; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            server.EntMan.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, 8.5f, 0.5f));
            runner = server.EntMan.SpawnEntity("MCXenoRunnerAI", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
        });

        await pair.RunTicksSync(30);
        await server.WaitAssertion(() =>
        {
            var actions = server.System<SharedRMCActionsSystem>();
            var evasion = actions.GetActionsWithEvent<MCXenoEvasionActionEvent>(runner).Single();
            Assert.That(server.EntMan.GetComponent<ActionComponent>(evasion).Cooldown, Is.Not.Null);
            Assert.That(server.EntMan.GetComponent<TransformComponent>(runner).LocalPosition.X, Is.GreaterThan(1f));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RunnerCrossesASiloInASingleTileCorridor()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid runner = default;
        await server.WaitPost(() =>
        {
            for (var x = 0; x <= 9; x++)
            {
                server.System<SharedMapSystem>().SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            server.EntMan.SpawnEntity("MCXenoStructureSilo", new EntityCoordinates(map.Grid, 4.5f, 0.5f));
            runner = server.EntMan.SpawnEntity("MCXenoRunner", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            server.EntMan.EnsureComponent<ActiveNPCComponent>(runner);
            server.EntMan.EnsureComponent<InputMoverComponent>(runner);
            var goal = new EntityCoordinates(map.Grid, 8.5f, 0.5f);
            var steering = server.System<NPCSteeringSystem>().Register(runner, goal);
            server.System<NPCSteeringSystem>().ConfigureFloorRoute(steering, 0.5f,
                PathFlags.Interact | PathFlags.OpenResinDoors);
        });

        var crossed = false;
        for (var i = 0; i < 40 && !crossed; i++)
        {
            await pair.RunTicksSync(5);
            await server.WaitPost(() =>
                crossed = server.EntMan.GetComponent<TransformComponent>(runner).LocalPosition.X > 6f);
        }

        Assert.That(crossed, Is.True);
        await pair.CleanReturnAsync();
    }

    private static readonly TestCaseData[] ExplorationObstacles =
    [
        new("MCDoorXenoResinThick", true),
        new("MCAirlockColony", true),
        new("MCBarricadeMetal", true),
        new("MCBarricadeMetal", false),
    ];

    [TestCaseSource(nameof(ExplorationObstacles))]
    public async Task ExploringDronePassesThroughAnObstructedCorridor(string obstaclePrototype, bool vertical)
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid drone = default;
        EntityUid obstacle = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var offset = 0; offset <= 10; offset++)
            {
                maps.SetTile(map.Grid, vertical ? new Vector2i(0, offset) : new Vector2i(offset, 0), map.Tile.Tile);
            }

            var site = vertical
                ? new EntityCoordinates(map.Grid, 0.5f, 3.5f)
                : new EntityCoordinates(map.Grid, 3.5f, 0.5f);
            obstacle = server.EntMan.SpawnEntity(obstaclePrototype, site);
            if (obstaclePrototype == "MCAirlockColony")
            {
                server.System<SharedDoorSystem>().SetState(obstacle, DoorState.Welded);
            }
        });

        await pair.RunTicksSync(45);
        await server.WaitPost(() =>
        {
            drone = server.EntMan.SpawnEntity("MCXenoDroneAI", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            server.EntMan.RemoveComponent<XenoConstructionComponent>(drone);
        });

        var crossed = false;
        var longestStuck = System.TimeSpan.Zero;
        for (var i = 0; i < 180 && !crossed; i++)
        {
            await pair.RunTicksSync(10);
            await server.WaitPost(() =>
            {
                var position = server.EntMan.GetComponent<TransformComponent>(drone).LocalPosition;
                crossed = (vertical ? position.Y : position.X) > 4.5f;
                if (server.EntMan.TryGetComponent<NPCSteeringComponent>(drone, out var steering))
                {
                    var stuck = server.Timing.CurTime - steering.LastStuckTime;
                    if (stuck > longestStuck)
                    {
                        longestStuck = stuck;
                    }
                }
            });
        }

        await server.WaitAssertion(() =>
        {
            var position = server.EntMan.GetComponent<TransformComponent>(drone).LocalPosition;
            var status = server.EntMan.TryGetComponent<NPCSteeringComponent>(drone, out var steering)
                ? $"{steering.Status} toward {steering.Coordinates}, flags {steering.Flags}, " +
                  $"path nodes {steering.CurrentPath.Count}, breaching {steering.BreachingPath}"
                : "no steering";
            var damage = server.EntMan.TryGetComponent<DamageableComponent>(obstacle, out var damageable)
                ? damageable.TotalDamage.Float()
                : -1f;
            Assert.That(crossed, Is.True, $"Drone at {position}, {status}, stuck for {longestStuck}, " +
                $"damage to {obstaclePrototype} {damage}.");
            if (obstaclePrototype == "MCDoorXenoResinThick")
            {
                Assert.That(server.EntMan.GetComponent<DamageableComponent>(obstacle).TotalDamage.Float(), Is.Zero);
            }
            else
            {
                Assert.That(server.EntMan.EntityExists(obstacle), Is.False);
            }
        });
        await pair.CleanReturnAsync();
    }

    private static readonly bool[] SidePassages = [false, true];

    [TestCaseSource(nameof(SidePassages))]
    public async Task DroneReachesPreyAroundOrThroughBarricade(bool sidePassage)
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid barricade = default;
        EntityUid drone = default;
        EntityUid human = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var y = 0; y < 7; y++)
            {
                maps.SetTile(map.Grid, new Vector2i(0, y), map.Tile.Tile);
                if (sidePassage)
                {
                    maps.SetTile(map.Grid, new Vector2i(1, y), map.Tile.Tile);
                }
            }

            // A closer hostile is sealed off on the other side of the wall.
            maps.SetTile(map.Grid, new Vector2i(-1, 0), map.Tile.Tile);
            maps.SetTile(map.Grid, new Vector2i(-2, 0), map.Tile.Tile);
            server.EntMan.SpawnEntity("MCWallGrayRegular", new EntityCoordinates(map.Grid, -0.5f, 0.5f));
            server.EntMan.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, -1.5f, 0.5f));

            barricade = server.EntMan.SpawnEntity("MCBarricadeMetal", new EntityCoordinates(map.Grid, 0.5f, 3.5f));
            human = server.EntMan.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, 0.5f, 5.5f));
            drone = server.EntMan.SpawnEntity("MCXenoDroneAI", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
        });

        for (var i = 0; i < 24; i++)
        {
            await pair.RunTicksSync(10);
            var reached = false;
            await server.WaitPost(() =>
            {
                reached = sidePassage
                    ? server.EntMan.GetComponent<TransformComponent>(drone).LocalPosition.Y > 3.5f
                    : server.EntMan.GetComponent<DamageableComponent>(barricade).TotalDamage.Float() > 20f;
            });
            if (reached)
            {
                break;
            }
        }

        await server.WaitAssertion(() =>
        {
            var memory = server.EntMan.GetComponent<MCAIAgentComponent>(drone).Memory;
            Assert.That(memory.ContainerTryGet<EntityUid>("hostile", out var target), Is.True);
            var pos = server.EntMan.GetComponent<TransformComponent>(drone).LocalPosition;
            Assert.That(target, Is.EqualTo(human), $"Drone at {pos}, goal {memory.StateHas("Enemy")}.");
            var damage = server.EntMan.GetComponent<DamageableComponent>(barricade).TotalDamage.Float();
            if (sidePassage)
            {
                var position = server.EntMan.GetComponent<TransformComponent>(drone).LocalPosition;
                Assert.That(position.Y, Is.GreaterThan(3.5f), $"Drone stopped at {position}.");
                Assert.That(damage, Is.Zero);
                return;
            }

            Assert.That(damage, Is.GreaterThan(20f), "The drone must keep attacking across melee cooldowns.");
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BarricadeBlocksOnlyItsEdgeAndCanBeBreachedWhenTheDetourCloses()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var maps = server.System<SharedMapSystem>();
        var paths = server.System<PathfindingSystem>();
        var start = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
        var end = new EntityCoordinates(map.Grid, 0.5f, 3.5f);
        EntityUid drone = default;

        await server.WaitPost(() =>
        {
            for (var y = 0; y < 4; y++)
            {
                maps.SetTile(map.Grid, new Vector2i(0, y), map.Tile.Tile);
                maps.SetTile(map.Grid, new Vector2i(1, y), map.Tile.Tile);
            }

            drone = server.EntMan.SpawnEntity("MCXenoDrone", start);
            server.EntMan.SpawnEntity("MCBarricadeMetal", new EntityCoordinates(map.Grid, 0.5f, 2.5f));
        });

        async Task<PathResultEvent> FindPath(PathFlags flags)
        {
            Task<PathResultEvent> pending = null!;
            await server.WaitPost(() =>
                pending = paths.GetPathSafe(drone, start, end, 0f, CancellationToken.None, flags));
            for (var i = 0; i < 60 && !pending.IsCompleted; i++)
            {
                await pair.RunTicksSync(2);
            }

            Assert.That(pending.IsCompletedSuccessfully, Is.True);
            return await pending;
        }

        await pair.RunTicksSync(45);
        var detour = await FindPath(PathFlags.None);
        Assert.That(detour.Result, Is.EqualTo(PathResult.Path));
        Assert.That(detour.Path.Exists(node => node.Box.Center.X > 1f), Is.True);

        await server.WaitPost(() =>
        {
            for (var y = 0; y < 4; y++)
            {
                maps.SetTile(map.Grid, new Vector2i(1, y), Tile.Empty);
            }
        });

        await pair.RunTicksSync(45);
        Assert.That((await FindPath(PathFlags.None)).Result, Is.EqualTo(PathResult.NoPath));
        var breach = await FindPath(PathFlags.BreakBarricades);
        Assert.That(breach.Result, Is.EqualTo(PathResult.Path));
        Assert.That(breach.Path.Exists(node => (node.Data.Flags & PathfindingBreadcrumbFlag.Barricade) != 0), Is.True);
        await pair.CleanReturnAsync();
    }
}
