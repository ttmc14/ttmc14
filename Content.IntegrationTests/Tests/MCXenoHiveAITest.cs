using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Content.Server.Explosion.EntitySystems;
using Content.Server._MC.AI.Actions;
using Content.Server._MC.Xeno.Hive.Planning;
using Content.Server._MC.AI;
using Content.Server.Ghost.Roles;
using Content.Server.Ghost.Roles.Components;
using Content.Server.NPC.Components;
using Content.Server.NPC.Pathfinding;
using Content.Server.NPC.Systems;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Damage;
using Content.Shared._MC.AI;
using Content.Shared._MC.Engineering.Miners.Components;
using Content.Shared._MC.Engineering.Miners.Events;
using Content.Shared._MC.Xeno.Abilities.Drone.AcidicSalve;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly.Components;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly.Events;
using Content.Shared._MC.Xeno.Constructions.AcidWell;
using Content.Shared._MC.Xeno.Evolution;
using Content.Shared._MC.Xeno.Heal;
using Content.Shared._MC.Xeno.Hive.Components;
using Content.Shared._MC.Xeno.Hive.Planning;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._MC.Xeno.Spit;
using Content.Shared._RMC14.Actions;
using Content.Shared._RMC14.Atmos;
using Content.Shared._RMC14.Xenonids.Construction.Events;
using Content.Shared._RMC14.Xenonids.Evolution;
using Content.Shared._RMC14.Xenonids.Pheromones;
using Content.Shared._RMC14.Xenonids.Plasma;
using Content.Shared._RMC14.Xenonids.Rest;
using Content.Shared._RMC14.Xenonids.Weeds;
using Content.Shared.CCVar;
using Content.Shared.DoAfter;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Examine;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.NPC;
using Content.Shared.Physics;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests;

[TestFixture]
public sealed class MCXenoHiveAITest
{
    private static PoolSettings Settings => new() { Map = "MCTalos", Dirty = true };

    [Test]
    public async Task XenoSensorFiltersReferToFactsProducedByTheirProfiles()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            foreach (var prototype in server.ProtoMan.EnumeratePrototypes<EntityPrototype>())
            {
                if (!prototype.TryGetComponent(out MCAIAgentComponent agent, server.EntMan.ComponentFactory))
                    continue;

                var sensors = agent.InlineSensors.Concat(agent.Presets.Values.SelectMany(id =>
                    server.ProtoMan.Index(id).Modules.Sensors.Values)).ToList();
                var outputs = sensors.Select(sensor => sensor.ConditionKey).ToHashSet();
                // The survival sensor publishes additional facts before it returns Threatened.
                if (outputs.Contains(MCAIFacts.Threatened))
                {
                    outputs.Add(MCAIFacts.Retreat);
                    outputs.Add(MCAIFacts.Recover);
                }

                Assert.That(MCAISystem.TryOrderSensors(sensors), Is.True, prototype.ID);
                foreach (var key in sensors.SelectMany(sensor => sensor.Filter.Keys))
                {
                    Assert.That(outputs, Does.Contain(key), prototype.ID);
                }
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task FireAvoidingPathTakesAnOpenDetour()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var start = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
        var goal = new EntityCoordinates(map.Grid, 8.5f, 0.5f);
        var hazard = new Vector2i(4, 0);
        EntityUid xeno = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = 0; x <= 8; x++)
            {
                for (var y = -1; y <= 1; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            xeno = server.EntMan.SpawnEntity("MCXenoDefender", start);
            server.EntMan.SpawnEntity("RMCTileFire", new EntityCoordinates(map.Grid, 4.5f, 0.5f));
        });

        await pair.RunTicksSync(12);
        Task<PathResultEvent> path = null!;
        await server.WaitPost(() => path = server.System<PathfindingSystem>().GetPath(
            xeno, start, goal, 0f, CancellationToken.None, PathFlags.AvoidFire));
        for (var i = 0; i < 20 && !path.IsCompleted; i++)
        {
            await pair.RunTicksSync(3);
        }

        Assert.That(path.IsCompleted, Is.True);
        var result = await path;
        Assert.That(result.Result, Is.EqualTo(PathResult.Path));
        Assert.That(result.Path.Any(poly => poly.Box.Center.Floored() == hazard), Is.False);
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DeadXenoDropsItsPlanAndStopsUpdatingUntilRevived()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid xeno = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = 0; x < 9; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            xeno = server.EntMan.SpawnEntity("MCXenoDefenderAI", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            server.EntMan.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, 7.5f, 0.5f));
        });

        var started = false;
        for (var i = 0; i < 40 && !started; i++)
        {
            await pair.RunTicksSync(2);
            await server.WaitPost(() => started = server.EntMan.HasComponent<NPCSteeringComponent>(xeno));
        }

        Assert.That(started, Is.True);
        TimeSpan sensorDeadline = default;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var agent = entities.GetComponent<MCAIAgentComponent>(xeno);
            var timedSensor = agent.Sensors.First(sensor => sensor.UpdateInterval > TimeSpan.Zero);
            sensorDeadline = timedSensor.UpdateNext;

            var doAfter = server.System<SharedDoAfterSystem>();
            var finish = new XenoSecreteStructureDoAfterEvent(entities.GetNetCoordinates(map.GridCoords),
                "MCWallXenoResinThick");
            var work = new DoAfterArgs(entities, xeno, TimeSpan.FromSeconds(5), finish, xeno);
            Assert.That(doAfter.TryStartDoAfter(work, out var id), Is.True);

            server.System<MobStateSystem>().ChangeMobState(xeno, MobState.Dead);
            server.System<MCAISystem>().AgentWake((xeno, agent));
            Assert.That(doAfter.IsRunning(id), Is.False);
            Assert.That(agent.Plan.Has, Is.False);
            Assert.That(entities.HasComponent<ActiveNPCComponent>(xeno), Is.False);
            Assert.That(entities.HasComponent<NPCSteeringComponent>(xeno), Is.False);
        });

        await pair.RunTicksSync(50);
        await server.WaitAssertion(() =>
        {
            var agent = server.EntMan.GetComponent<MCAIAgentComponent>(xeno);
            var timedSensor = agent.Sensors.First(sensor => sensor.UpdateInterval > TimeSpan.Zero);
            Assert.That(timedSensor.UpdateNext, Is.EqualTo(sensorDeadline));
            Assert.That(agent.Plan.Has, Is.False);

            server.System<MobStateSystem>().ChangeMobState(xeno, MobState.Alive);
            Assert.That(server.EntMan.HasComponent<ActiveNPCComponent>(xeno), Is.True);
            Assert.That(timedSensor.UpdateNext, Is.GreaterThan(sensorDeadline));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RunnerReportsEnemyGroupAndWithdraws()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        EntityUid hive = default;
        EntityUid runner = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -12; x <= 12; x++)
            {
                for (var y = -1; y <= 1; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            hive = entities.SpawnEntity("MCXenoHive", origin);
            runner = entities.SpawnEntity("MCXenoRunnerAI", origin);
            server.System<MCSharedXenoHiveSystem>().SetHive(runner, hive);
            entities.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, 6.5f, 0.5f));
            entities.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, 8.5f, 0.5f));
        });

        var reported = false;
        var withdrew = false;
        for (var i = 0; i < 40 && !(reported && withdrew); i++)
        {
            await pair.RunTicksSync(5);
            await server.WaitPost(() =>
            {
                if (entities.TryGetComponent<MCHiveIntelComponent>(hive, out var intel))
                {
                    reported |= intel.Sectors.Values.Any(sector => sector.Reporter == runner && sector.EnemyCount >= 2);
                }

                var memory = entities.GetComponent<MCAIAgentComponent>(runner).Memory;
                withdrew |= memory.StateHas(MCAIFacts.Retreat) &&
                    entities.GetComponent<TransformComponent>(runner).LocalPosition.X < -1.5f;
            });
        }

        Assert.That(reported, Is.True);
        Assert.That(withdrew, Is.True);
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task TwoHuntersReceiveDifferentRunningMiners()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        EntityUid first = default;
        EntityUid second = default;
        EntityUid west = default;
        EntityUid east = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -12; x <= 12; x++)
            {
                for (var y = -1; y <= 1; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var hive = entities.SpawnEntity("MCXenoHive", origin);
            var hives = server.System<MCSharedXenoHiveSystem>();
            first = entities.SpawnEntity("MCXenoWarriorAI", origin);
            second = entities.SpawnEntity("MCXenoWarriorAI", new EntityCoordinates(map.Grid, 1.5f, 0.5f));
            hives.SetHive(first, hive);
            hives.SetHive(second, hive);
            west = SpawnRunningMiner(-10.5f);
            east = SpawnRunningMiner(10.5f);
        });

        EntityUid? firstTarget = null;
        EntityUid? secondTarget = null;
        for (var i = 0; i < 25 && (firstTarget is null || secondTarget is null); i++)
        {
            await pair.RunTicksSync(6);
            await server.WaitPost(() =>
            {
                firstTarget = ReadTarget(first);
                secondTarget = ReadTarget(second);
            });
        }

        Assert.That(new[] { firstTarget, secondTarget }, Is.EquivalentTo(new EntityUid?[] { west, east }));
        await pair.CleanReturnAsync();

        EntityUid? ReadTarget(EntityUid uid)
        {
            var memory = entities.GetComponent<MCAIAgentComponent>(uid).Memory;
            return memory.ContainerTryGet<EntityUid>("DemolitionTarget", out var target) ? target : null;
        }

        EntityUid SpawnRunningMiner(float x)
        {
            var miner = entities.SpawnEntity("MCMiner", new EntityCoordinates(map.Grid, x, 0.5f));
            foreach (var state in new[] { MCMinerState.Destroyed, MCMinerState.MediumDamage, MCMinerState.SmallDamage })
            {
                FinishMinerRepair(entities, first, miner, state);
            }

            return miner;
        }
    }

    [Test]
    public async Task HunterStopsRunningMinerAndReturnsAfterRepair()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        EntityUid damaged = default;
        EntityUid running = default;
        EntityUid hunter = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = 0; x <= 12; x++)
            {
                for (var y = -1; y <= 1; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            hunter = entities.SpawnEntity("MCXenoWarriorAI", origin);
            damaged = entities.SpawnEntity("MCMiner", new EntityCoordinates(map.Grid, 3.5f, 0.5f));
            running = entities.SpawnEntity("MCMiner", new EntityCoordinates(map.Grid, 9.5f, 0.5f));
            FinishMinerRepair(entities, hunter, damaged, MCMinerState.Destroyed);
            FinishMinerRepair(entities, hunter, damaged, MCMinerState.MediumDamage);
            FinishMinerRepair(entities, hunter, running, MCMinerState.Destroyed);
            FinishMinerRepair(entities, hunter, running, MCMinerState.MediumDamage);
            FinishMinerRepair(entities, hunter, running, MCMinerState.SmallDamage);
        });

        await WaitForShutdown();
        await server.WaitAssertion(() =>
        {
            Assert.That(State(damaged), Is.EqualTo(MCMinerState.SmallDamage));
            Assert.That(State(running), Is.EqualTo(MCMinerState.SmallDamage));
        });

        // Let the old order time out before completing the repair.
        await pair.RunTicksSync(70);
        await server.WaitPost(() => FinishMinerRepair(entities, hunter, running, MCMinerState.SmallDamage));
        await WaitForShutdown();
        await pair.CleanReturnAsync();

        MCMinerState State(EntityUid uid) => entities.GetComponent<MCMinerComponent>(uid).State;

        async Task WaitForShutdown()
        {
            var stopped = false;
            for (var i = 0; i < 45 && !stopped; i++)
            {
                await pair.RunTicksSync(10);
                await server.WaitPost(() => stopped = State(running) != MCMinerState.Running);
            }

            Assert.That(stopped, Is.True);
        }
    }

    internal static void FinishMinerRepair(IEntityManager entities, EntityUid user, EntityUid miner, MCMinerState state)
    {
        var ev = new MCMinerRepairDoAfterEvent(state);
        var args = new DoAfterArgs(entities, user, TimeSpan.Zero, ev, miner, miner);
        ev.DoAfter = new(0, args, TimeSpan.Zero);
        entities.EventBus.RaiseLocalEvent(miner, ev);
    }

    [Test]
    public async Task AutonomousXenoCannotBeTakenOverAndHasAShortExamineLabel()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
            Dirty = true,
        });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var session = server.PlayerMan.GetSessionById(pair.Client.Session!.UserId);
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var observer = entities.SpawnEntity("MobObserver", map.GridCoords);
            var xeno = entities.SpawnEntity("MCXenoMinionNymph", map.GridCoords);
            var regularXeno = entities.SpawnEntity("MCXenoDefender", map.GridCoords);
            var minds = server.System<SharedMindSystem>();
            var mind = minds.GetOrCreateMind(session.UserId);
            minds.TransferTo(mind.Owner, observer, mind: mind.Comp);

            Assert.That(minds.CanControl(regularXeno), Is.True);
            Assert.That(minds.CanControl(xeno), Is.False);
            Assert.That(entities.HasComponent<GhostRoleComponent>(xeno), Is.False);
            Assert.That(entities.HasComponent<GhostTakeoverAvailableComponent>(xeno), Is.False);

            var role = entities.EnsureComponent<GhostRoleComponent>(xeno);
            entities.EnsureComponent<GhostTakeoverAvailableComponent>(xeno);
            var roles = server.System<GhostRoleSystem>();
            Assert.That(roles.GhostRoles.Any(available => available.Owner == xeno), Is.False);
            var attempt = new TakeGhostRoleEvent(session);
            entities.EventBus.RaiseLocalEvent(xeno, ref attempt);
            Assert.That(attempt.TookRole, Is.False);
            roles.GhostRoleInternalCreateMindAndTransfer(session, xeno, xeno, role);

            minds.TransferTo(mind.Owner, xeno, ghostCheckOverride: true, mind: mind.Comp);
            minds.Visit(mind.Owner, xeno, mind.Comp);
            minds.ControlMob(session.UserId, xeno);
            server.PlayerMan.SetAttachedEntity(session, xeno, force: true);
            Assert.That(session.AttachedEntity, Is.EqualTo(observer));
            Assert.That(mind.Comp.OwnedEntity, Is.EqualTo(observer));
            Assert.That(mind.Comp.VisitingEntity, Is.Null);
            Assert.That(entities.HasComponent<ActorComponent>(xeno), Is.False);

            var examine = server.System<ExamineSystemShared>();
            var label = Loc.GetString("mc-ai-examine");
            Assert.That(examine.GetExamineText(xeno, observer).ToString(), Does.Contain(label));
            Assert.That(examine.GetExamineText(regularXeno, observer).ToString(), Does.Not.Contain(label));

            var regularRole = entities.EnsureComponent<GhostRoleComponent>(regularXeno);
            entities.EnsureComponent<GhostTakeoverAvailableComponent>(regularXeno);
            Assert.That(roles.Takeover(session, regularRole.Identifier), Is.True);
            Assert.That(session.AttachedEntity, Is.EqualTo(regularXeno));
            Assert.That(minds.TryGetMind(session, out _, out var newMind) && newMind.OwnedEntity == regularXeno,
                Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task NewXenoCastesHaveCombatActionsAndUseAcidSpit()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid spitter = default;
        EntityUid praetorian = default;
        await server.WaitAssertion(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -8; x <= 7; x++)
            {
                for (var y = -3; y <= 3; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            var hives = server.System<MCSharedXenoHiveSystem>();
            var hive = server.EntMan.SpawnEntity("MCXenoHive", map.GridCoords);
            spitter = Spawn("MCXenoSpitterAI", -1, "MCActionXenoSpitSpitter");
            praetorian = Spawn("MCXenoPraetorianAI", 1, "MCActionXenoSpitPraetorianAcid");
            Spawn("MCXenoBullAI", -3, "MCActionXenoGoreCharge", -7);
            Spawn("MCXenoCrusherAI", 0, "MCActionXenoCrusherForwardCharge", -7);
            Spawn("MCXenoBoilerAI", 3, "MCActionXenoSprayAcidBoiler", -7);
            server.EntMan.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, 5.5f, 0.5f));

            EntityUid Spawn(string prototype, int y, string ability, int x = 0)
            {
                var uid = server.EntMan.SpawnEntity(prototype, new EntityCoordinates(map.Grid, x + 0.5f, y + 0.5f));
                hives.SetHive(uid, hive);
                var agent = server.EntMan.GetComponent<MCAIAgentComponent>(uid);
                Assert.That(agent.Actions.OfType<MCAIActionUse>().Any(action => action.ActionPrototype.Id == ability),
                    Is.True, prototype);
                return uid;
            }
        });

        var fired = false;
        for (var i = 0; i < 20 && !fired; i++)
        {
            await pair.RunTicksSync(5);
            await server.WaitPost(() => fired = HasFired(spitter) && HasFired(praetorian));
        }

        Assert.That(fired, Is.True, "Both ranged castes should select their acid projectile and fire.");
        await pair.CleanReturnAsync();

        bool HasFired(EntityUid uid) =>
            server.EntMan.TryGetComponent<MCXenoSpitComponent>(uid, out var spit) &&
            spit.NextShot > TimeSpan.Zero;
    }

    [Test]
    public async Task WoundedDefenderRestsAndHealsWithSurplusPlasma()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
        EntityUid defender = default;
        var damagedHealth = 0f;
        var surplus = 0;
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var hives = server.System<MCSharedXenoHiveSystem>();
            var hive = entities.SpawnEntity("MCXenoHive", origin);
            defender = entities.SpawnEntity("MCXenoDefenderAI", origin);
            hives.SetHive(defender, hive);
            hives.SetHive(entities.SpawnEntity("MCXenoWeedsNode", origin), hive);

            var source = entities.SpawnEntity("MCXenoDrone", origin);
            var donor = server.System<MCXenoPlasmaSystem>();
            var plasma = server.System<XenoPlasmaSystem>();
            var reserve = entities.GetComponent<XenoPlasmaComponent>(defender);
            plasma.SetPlasma((defender, reserve), reserve.MaxPlasma - 10);
            var sourcePlasma = donor.GetPlasma(source);
            Assert.That(donor.TryTransferPlasma(source, defender, 40), Is.True);
            Assert.That(donor.GetPlasma(source), Is.EqualTo(sourcePlasma - 10));
            Assert.That(donor.TryTransferPlasma(source, defender, 40), Is.False);

            surplus = reserve.MaxPlasma + 20;
            plasma.SetPlasma((defender, reserve), surplus);
            donor.RegenPlasma(defender, 10);
            Assert.That(donor.GetPlasma(defender), Is.EqualTo(surplus));
            Assert.That(donor.TryTransferPlasma(source, defender, 40), Is.False);

            var heal = server.System<MCXenoHealSystem>();
            server.System<DamageableSystem>().TryChangeDamage(defender,
                new DamageSpecifier { DamageDict = { ["MCBrute"] = heal.GetHealthAlive(defender) * 0.3f } },
                ignoreResistances: true);
            damagedHealth = heal.GetHealth(defender);
        });

        await pair.RunTicksSync(30);
        await server.WaitAssertion(() =>
        {
            var memory = server.EntMan.GetComponent<MCAIAgentComponent>(defender).Memory;
            Assert.That(memory.StateHas("HealthRecovery"), Is.True);
            Assert.That(memory.StateHas("PlasmaRecovery"), Is.False);
            Assert.That(server.EntMan.HasComponent<XenoRestingComponent>(defender), Is.True);
        });

        await pair.RunTicksSync(650);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.System<MCXenoHealSystem>().GetHealth(defender), Is.GreaterThan(damagedHealth));
            Assert.That(server.System<MCXenoPlasmaSystem>().GetPlasma(defender), Is.EqualTo(surplus));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HivePlansToClearAWindowInItsFortificationFootprint()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
        var site = new EntityCoordinates(map.Grid, 2.5f, 1.5f);
        EntityUid hive = default;
        EntityUid builder = default;
        EntityUid window = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -5; x <= 5; x++)
            {
                for (var y = -5; y <= 5; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            var hives = server.System<MCSharedXenoHiveSystem>();
            hive = server.EntMan.SpawnEntity("MCXenoHive", origin);
            builder = server.EntMan.SpawnEntity("MCXenoDroneAI", origin);
            hives.SetHive(builder, hive);
            hives.SetHive(server.EntMan.SpawnEntity("MCXenoWeedsNode", origin), hive);
            window = server.EntMan.SpawnEntity("MCWindowColony", site);
        });

        var found = false;
        for (var i = 0; i < 50 && !found; i++)
        {
            await pair.RunTicksSync(5);
            await server.WaitPost(() =>
            {
                var memory = server.EntMan.GetComponent<MCAIAgentComponent>(builder).Memory;
                found = server.System<MCHivePlanningSystem>().GetConstructionObstructions(builder).Contains(window) &&
                        memory.ContainerTryGet<EntityUid>("ConstructionObstruction", out var target) &&
                        target == window;
            });
        }

        Assert.That(found, Is.True, "The hive should reserve the wall tile and assign its window for clearing.");
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DroneCanPlantFromTheEdgeOfItsAssignedTile()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var site = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var uid = entities.SpawnEntity("MCXenoDroneAI", new EntityCoordinates(map.Grid, 0.08f, 0.85f));
            var agent = entities.GetComponent<MCAIAgentComponent>(uid);
            var member = entities.GetComponent<MCHiveMemberComponent>(uid);
            server.System<MCHivePlanningSystem>().SetOrder((uid, member), MCHiveOrder.Plant, site);
            var move = agent.Actions.OfType<MCAIActionMoveToTarget>().Single(action => action.TargetKey == "PlantSite");
            var plant = agent.Actions.OfType<MCAIActionUse>().Single(action => action.AtTargetKey == "PlantSite");
            agent.Memory.ContainerSet("PlantSite", new EntityCoordinates(map.Grid, -0.5f, 0.5f));
            Assert.That(plant.RaiseUpdate(entities, (uid, agent), 0f), Is.EqualTo(MCAIActionStatus.Failed));

            agent.Memory.ContainerSet("PlantSite", site);
            Assert.That(move.RaiseUpdate(entities, (uid, agent), 0f), Is.EqualTo(MCAIActionStatus.Finished));
            Assert.That(plant.RaiseUpdate(entities, (uid, agent), 0f), Is.EqualTo(MCAIActionStatus.Finished));
            Assert.That(server.System<SharedXenoWeedsSystem>().IsOnWeeds(map.Grid, site, sourceOnly: true), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DroneSkipsNodesClearedGroundAndForeignWeedsWhenBuildingAWall()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var approach = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var site = new EntityCoordinates(map.Grid, 1.5f, 0.5f);
            server.System<SharedMapSystem>().SetTile(map.Grid, new Vector2i(1, 0), map.Tile.Tile);
            var drone = entities.SpawnEntity("MCXenoDroneAI", approach);
            var member = entities.GetComponent<MCHiveMemberComponent>(drone);
            var agent = entities.GetComponent<MCAIAgentComponent>(drone);
            var wall = agent.Actions.OfType<MCAIActionUse>()
                .Single(action => action.HiveOrder == MCHiveOrder.BuildWall);
            var node = entities.SpawnEntity("MCXenoWeedsNode", site);
            var planner = server.System<MCHivePlanningSystem>();
            planner.SetOrder((drone, member), MCHiveOrder.BuildWall, site, approach);
            Assert.That(member.Order, Is.EqualTo(MCHiveOrder.None));
            Assert.That(server.System<SharedXenoWeedsSystem>().GetWeedsOnFloor(site, sourceOnly: true),
                Is.EqualTo(node));
            entities.DeleteEntity(node);

            var weeds = entities.SpawnEntity("MCXenoWeeds", site);
            planner.SetOrder((drone, member), MCHiveOrder.BuildWall, site, approach);
            Assert.That(member.Order, Is.EqualTo(MCHiveOrder.BuildWall));
            agent.Memory.ContainerSet("WallSite", site);
            agent.Memory.ContainerSet("WallApproach", approach);
            entities.DeleteEntity(weeds);

            Assert.That(wall.RaiseUpdate(entities, (drone, agent), 0f), Is.EqualTo(MCAIActionStatus.Failed));
            Assert.That(member.Order, Is.EqualTo(MCHiveOrder.None));
            Assert.That(member.Destination, Is.EqualTo(site));
            Assert.That(member.WorkPosition, Is.Null);
            Assert.That(member.FailedDestinations, Is.Empty);

            weeds = entities.SpawnEntity("MCXenoWeeds", site);
            var foreignHive = entities.SpawnEntity("MCXenoHive", site);
            server.System<MCSharedXenoHiveSystem>().SetHive(weeds, foreignHive);
            planner.SetOrder((drone, member), MCHiveOrder.BuildWall, site, approach);
            Assert.That(wall.RaiseUpdate(entities, (drone, agent), 0f), Is.EqualTo(MCAIActionStatus.Failed));
            Assert.That(member.Order, Is.EqualTo(MCHiveOrder.None));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task NymphChoosesAdjacentWallWhileSupportedDoorIsPending()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var wall = new EntityCoordinates(map.Grid, 2.5f, 1.5f);
        var door = new EntityCoordinates(map.Grid, -1.5f, 0.5f);
        var approach = new EntityCoordinates(map.Grid, 3.5f, 1.5f);
        EntityUid hive = default;
        EntityUid nymph = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            var hives = server.System<MCSharedXenoHiveSystem>();
            for (var x = -5; x <= 5; x++)
            {
                for (var y = -2; y <= 2; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            hive = server.EntMan.SpawnEntity("MCXenoHive", origin);
            hives.SetHive(server.EntMan.SpawnEntity("MCXenoStructureSilo", origin), hive);
            server.EntMan.SpawnEntity("MCWallLvRock", new EntityCoordinates(map.Grid, -1.5f, -0.5f));
            hives.SetHive(server.EntMan.SpawnEntity("MCXenoWeedsFireproof", wall), hive);
            hives.SetHive(server.EntMan.SpawnEntity("MCXenoWeedsFireproof", door), hive);
            nymph = server.EntMan.SpawnEntity("MCXenoMinionNymph", approach);
            hives.SetHive(nymph, hive);
        });

        var assigned = false;
        for (var i = 0; i < 120 && !assigned; i++)
        {
            await pair.RunTicksSync(1);
            await server.WaitPost(() =>
            {
                var member = server.EntMan.GetComponent<MCHiveMemberComponent>(nymph);
                if (member.Order == MCHiveOrder.None)
                    return;

                var pending = server.EntMan.GetComponent<MCHivePlanComponent>(hive).Pending;
                Assert.That(pending[door], Is.EqualTo(MCHiveOrder.BuildDoor));
                Assert.That(member.Order, Is.EqualTo(MCHiveOrder.BuildWall));
                Assert.That(member.Destination, Is.EqualTo(wall));
                Assert.That(member.WorkPosition, Is.EqualTo(approach));
                assigned = true;
            });
        }

        Assert.That(assigned, Is.True);
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HiveClosesBayJunctionsAndProtectsTheWeededCore()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var center = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
        EntityUid hive = default;
        EntityUid builder = default;
        EntityUid weeds = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -5; x <= 5; x++)
            {
                for (var y = -5; y <= 5; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            var hives = server.System<MCSharedXenoHiveSystem>();
            hive = server.EntMan.SpawnEntity("MCXenoHive", center);
            builder = server.EntMan.SpawnEntity("MCXenoMinionNymph", center);
            hives.SetHive(builder, hive);
            weeds = server.EntMan.SpawnEntity("MCXenoWeedsProto", center);
            hives.SetHive(weeds, hive);
            var member = server.EntMan.GetComponent<MCHiveMemberComponent>(builder);
            server.System<MCHivePlanningSystem>().SetOrder((builder, member), MCHiveOrder.Plant, center);
            Assert.That(member.Order, Is.EqualTo(MCHiveOrder.None));
        });

        var surveyed = false;
        for (var i = 0; i < 30 && !surveyed; i++)
        {
            await pair.RunTicksSync(2);
            await server.WaitPost(() =>
            {
                if (!server.EntMan.TryGetComponent<MCHivePlanComponent>(hive, out var plan) || plan.Sites.Count == 0)
                    return;

                Assert.That(plan.Pending.Keys, Does.Not.Contain(center));
                Assert.That(server.System<SharedXenoWeedsSystem>().GetWeedsOnFloor(center), Is.EqualTo(weeds));
                for (var offset = -2; offset <= 2; offset++)
                {
                    foreach (var side in new[] { -2, 2 })
                    {
                        AssertSegment(offset, side);
                        AssertSegment(side, offset);
                    }
                }

                Assert.That(plan.Sites[new EntityCoordinates(map.Grid, -0.5f, 1.5f)],
                    Is.EqualTo(MCHiveOrder.BuildWall));
                Assert.That(plan.Sites[new EntityCoordinates(map.Grid, 1.5f, -0.5f)],
                    Is.EqualTo(MCHiveOrder.BuildWall));
                surveyed = true;

                void AssertSegment(int x, int y)
                {
                    var site = new EntityCoordinates(map.Grid, x + 0.5f, y + 0.5f);
                    Assert.That(plan.Sites.GetValueOrDefault(site),
                        Is.AnyOf(MCHiveOrder.BuildWall, MCHiveOrder.BuildDoor), $"Gap at {x}, {y}.");
                }
            });
        }

        Assert.That(surveyed, Is.True);
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task CavePartitionSpansAnOffGridOpeningWithPatchyWeeds()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "MCPlanetMarsCave");
        var center = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
        EntityUid hive = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -2; x <= 8; x++)
            {
                for (var y = -3; y <= 4; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            var entities = server.EntMan;
            var hives = server.System<MCSharedXenoHiveSystem>();
            hive = entities.SpawnEntity("MCXenoHive", center);
            hives.SetHive(entities.SpawnEntity("MCXenoMinionNymph", center), hive);
            entities.SpawnEntity("MCWallLvRock", new EntityCoordinates(map.Grid, 4.5f, -0.5f));
            entities.SpawnEntity("MCWallLvRock", new EntityCoordinates(map.Grid, 4.5f, 3.5f));
            var weeded = new EntityCoordinates(map.Grid, 4.5f, 0.5f);
            hives.SetHive(entities.SpawnEntity("MCXenoWeedsFireproof", weeded), hive);
        });

        var surveyed = false;
        for (var i = 0; i < 90 && !surveyed; i++)
        {
            await pair.RunTicksSync(2);
            await server.WaitPost(() =>
            {
                if (!server.EntMan.TryGetComponent<MCHivePlanComponent>(hive, out var plan) || plan.Sites.Count == 0)
                    return;

                var weeded = new EntityCoordinates(map.Grid, 4.5f, 0.5f);
                var bare = new EntityCoordinates(map.Grid, 4.5f, 2.5f);
                var door = new EntityCoordinates(map.Grid, 4.5f, 1.5f);
                Assert.That(plan.Pending[weeded], Is.EqualTo(MCHiveOrder.BuildWall));
                Assert.That(plan.Sites[door], Is.EqualTo(MCHiveOrder.BuildDoor));
                Assert.That(plan.Sites.GetValueOrDefault(new EntityCoordinates(map.Grid, 3.5f, 1.5f)),
                    Is.Not.EqualTo(MCHiveOrder.BuildWall));
                Assert.That(plan.Sites[bare], Is.EqualTo(MCHiveOrder.BuildWall));
                Assert.That(plan.Pending.Keys, Does.Not.Contain(bare));
                Assert.That(plan.Pending.Any(site => site.Value == MCHiveOrder.Plant &&
                    server.System<SharedTransformSystem>().InRange(site.Key, bare, 1.01f)), Is.True);
                surveyed = true;
            });
        }

        Assert.That(surveyed, Is.True);
        await pair.CleanReturnAsync();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task XenoOpensResinDoorAndWaitsForPassage(bool usePathfinding)
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid xeno = default;
        EntityUid door = default;
        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(CCVars.NPCPathfinding, usePathfinding);
            var maps = server.System<SharedMapSystem>();
            for (var x = 0; x <= 5; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            var entities = server.EntMan;
            xeno = entities.SpawnEntity("MCXenoDefender", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            door = entities.SpawnEntity("MCDoorXenoResinThick", new EntityCoordinates(map.Grid, 2.5f, 0.5f));
            var doorComponent = entities.GetComponent<DoorComponent>(door);
            doorComponent.BumpOpen = false;
            doorComponent.OpenTimeOne = TimeSpan.FromSeconds(1.4);
            Assert.That(server.System<SharedDoorSystem>().HasAccess(door, xeno), Is.True);

            entities.EnsureComponent<ActiveNPCComponent>(xeno);
            entities.EnsureComponent<InputMoverComponent>(xeno);
            var destination = new EntityCoordinates(map.Grid, 4.5f, 0.5f);
            var steering = server.System<NPCSteeringSystem>().Register(xeno, destination);
            server.System<NPCSteeringSystem>().ConfigureFloorRoute(steering, 0.5f,
                PathFlags.Interact | PathFlags.OpenResinDoors,
                CollisionGroup.Impassable | CollisionGroup.InteractImpassable);
        });

        TimeSpan? openingDeadline = null;
        var crossed = false;
        for (var i = 0; i < 75 && !crossed; i++)
        {
            await pair.RunTicksSync(6);
            await server.WaitAssertion(() =>
            {
                var component = server.EntMan.GetComponent<DoorComponent>(door);
                if (component.State == DoorState.Opening && !component.Partial)
                {
                    openingDeadline ??= component.NextStateChange;
                    Assert.That(component.NextStateChange, Is.EqualTo(openingDeadline));
                }

                crossed = server.EntMan.GetComponent<NPCSteeringComponent>(xeno).Status == SteeringStatus.InRange;
            });
        }

        await server.WaitAssertion(() =>
        {
            var position = server.EntMan.GetComponent<TransformComponent>(xeno).Coordinates;
            var state = server.EntMan.GetComponent<DoorComponent>(door).State;
            var status = server.EntMan.GetComponent<NPCSteeringComponent>(xeno).Status;
            var details = $"Xeno at {position}, door {state}, steering {status}";
            Assert.That(openingDeadline, Is.Not.Null, $"Steering should initiate opening. {details}");
            Assert.That(crossed, Is.True, $"The xeno should continue through the door once passable. {details}");
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task NymphBuildsADoorBetweenCaveWalls()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "MCPlanetMarsCave");
        var opening = new EntityCoordinates(map.Grid, 3.5f, 0.5f);
        EntityUid hive = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = 0; x <= 6; x++)
            {
                for (var y = -1; y <= 1; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                    if (y != 0)
                    {
                        server.EntMan.SpawnEntity("MCWallLvRock", new EntityCoordinates(map.Grid, x + 0.5f, y + 0.5f));
                    }
                }
            }

            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            hive = server.EntMan.SpawnEntity("MCXenoHive", origin);
            var nymph = server.EntMan.SpawnEntity("MCXenoMinionNymph", origin);
            server.System<MCSharedXenoHiveSystem>().SetHive(nymph, hive);
        });

        var built = false;
        for (var i = 0; i < 90 && !built; i++)
        {
            await pair.RunTicksSync(20);
            await server.WaitPost(() =>
            {
                if (!server.EntMan.TryGetComponent<MCHivePlanComponent>(hive, out var plan))
                    return;

                Assert.That(plan.Sites.Values, Does.Not.Contain(MCHiveOrder.BuildWall));
                Assert.That(plan.Sites.Values, Does.Not.Contain(MCHiveOrder.BuildWell));
                Assert.That(plan.Sites.Values, Does.Not.Contain(MCHiveOrder.StockJelly));
                var query = server.EntMan.EntityQueryEnumerator<MetaDataComponent, TransformComponent>();
                while (query.MoveNext(out var meta, out var xform))
                {
                    built |= meta.EntityPrototype?.ID == "MCDoorXenoResinThick" && xform.Coordinates == opening;
                }
            });
        }

        Assert.That(built, Is.True, "A nymph should seed the cave floor and build a door supported by rock.");
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task NymphsFortifyColonizedOpenGroundBeyondTheHiveCenter()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
        EntityUid hive = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            var hives = server.System<MCSharedXenoHiveSystem>();
            for (var x = -5; x <= 11; x++)
            {
                for (var y = -5; y <= 5; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            hive = server.EntMan.SpawnEntity("MCXenoHive", origin);
            hives.SetHive(server.EntMan.SpawnEntity("MCXenoStructureSilo", origin), hive);
            foreach (var x in new[] { 0, 3, 6, 9 })
            {
                var floor = new EntityCoordinates(map.Grid, x + 0.5f, 1.5f);
                hives.SetHive(server.EntMan.SpawnEntity("MCXenoWeedsNode", floor), hive);
                hives.SetHive(server.EntMan.SpawnEntity("MCXenoMinionNymph", floor), hive);
            }
        });

        var walls = new HashSet<EntityCoordinates>();
        var doors = new HashSet<EntityCoordinates>();
        for (var i = 0; i < 180; i++)
        {
            await pair.RunTicksSync(20);
            await server.WaitPost(() =>
            {
                var query = server.EntMan.EntityQueryEnumerator<MetaDataComponent, TransformComponent>();
                while (query.MoveNext(out var meta, out var xform))
                {
                    if (xform.GridUid != map.Grid.Owner)
                        continue;

                    if (meta.EntityPrototype?.ID == "MCWallXenoResinThick")
                    {
                        walls.Add(xform.Coordinates);
                    }

                    if (meta.EntityPrototype?.ID == "MCDoorXenoResinThick")
                    {
                        doors.Add(xform.Coordinates);
                    }
                }
            });
            if (walls.Count > 4 && doors.Count > 2 && doors.Any(site => site.X >= 8))
            {
                break;
            }
        }

        Assert.That(walls.Count, Is.GreaterThan(4));
        Assert.That(doors.Count, Is.GreaterThan(2));
        Assert.That(doors.Any(site => site.X >= 8), Is.True, "The outer weed beds should also receive cover.");
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HiveLayoutIsHiddenFromBuildersAndCanBeToggledByDebugObservers()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
            Dirty = true,
        });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var session = server.PlayerMan.GetSessionById(client.Session!.UserId);
        var previous = session.AttachedEntity;
        NetEntity observer = default;
        EntityUid builder = default;
        EntityUid hive = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -4; x <= 4; x++)
            {
                for (var y = -4; y <= 4; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var uid = server.EntMan.SpawnEntity("MobObserver", origin);
            observer = server.EntMan.GetNetEntity(uid);
            hive = server.EntMan.SpawnEntity("MCXenoHive", origin);
            var drone = server.EntMan.SpawnEntity("MCXenoDroneAI", origin);
            builder = server.EntMan.SpawnEntity("MCXenoDrone", origin);
            var hives = server.System<MCSharedXenoHiveSystem>();
            hives.SetHive(drone, hive);
            hives.SetHive(builder, hive);
            server.PlayerMan.SetAttachedEntity(session, builder);
        });

        var hasPendingSites = false;
        for (var i = 0; i < 12 && !hasPendingSites; i++)
        {
            await pair.RunTicksSync(20);
            await server.WaitPost(() =>
                hasPendingSites = server.EntMan.TryGetComponent<MCHivePlanComponent>(hive, out var plan) &&
                    plan.Pending.Count > 0);
        }

        Assert.That(hasPendingSites, Is.True);
        await pair.RunTicksSync(1);
        await server.WaitAssertion(() =>
            Assert.That(server.EntMan.HasComponent<MCHiveBasePreviewComponent>(builder), Is.False));
        await server.WaitPost(() => server.PlayerMan.SetAttachedEntity(session, server.EntMan.GetEntity(observer)));
        await pair.RunTicksSync(10);
        await pair.WaitClientCommand("mc_hive_plan");
        var visible = false;
        for (var i = 0; i < 12 && !visible; i++)
        {
            await pair.RunTicksSync(20);
            await client.WaitPost(() =>
            {
                visible = client.EntMan.TryGetComponent<MCHiveBasePreviewComponent>(client.EntMan.GetEntity(observer),
                    out var preview) &&
                    preview.Sites.Values.Any(proto => proto.Id == "MCDoorXenoResinThick") &&
                    preview.Sites.Values.Any(proto => proto.Id == "MCWallXenoResinThick");
            });
        }

        Assert.That(visible, Is.True, "The observer should see the intended doors and walls before completion.");
        await pair.WaitClientCommand("mc_hive_plan");
        await pair.RunTicksSync(10);
        await client.WaitAssertion(() =>
            Assert.That(client.EntMan.HasComponent<MCHiveBasePreviewComponent>(client.EntMan.GetEntity(observer)),
                Is.False));
        await server.WaitPost(() => server.PlayerMan.SetAttachedEntity(session, previous));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task LarvaeFillDifferentRolesAndBuilderCompletesAPlannedWell()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid hive = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -8; x <= 8; x++)
            {
                for (var y = -8; y <= 8; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            hive = server.EntMan.SpawnEntity("MCXenoHive", origin);
            var hives = server.System<MCSharedXenoHiveSystem>();
            var evolution = server.System<XenoEvolutionSystem>();
            for (var i = 0; i < 2; i++)
            {
                var larva = server.EntMan.SpawnEntity("MCXenoRafikAI", origin);
                hives.SetHive(larva, hive);
                var evo = server.EntMan.GetComponent<XenoEvolutionComponent>(larva);
                evolution.SetPoints((larva, evo), evo.Max);
            }
        });

        EntityUid builder = default;
        var selected = new HashSet<string>();
        var marked = new HashSet<EntityCoordinates>();
        var built = false;
        var wallBuilt = false;
        var doorBuilt = false;
        var jellyStocked = false;
        var doorSites = new HashSet<EntityCoordinates>();
        var jellySites = new HashSet<EntityCoordinates>();
        for (var i = 0; i < 180 && !(built && wallBuilt && doorBuilt && jellyStocked); i++)
        {
            await pair.RunTicksSync(20);
            await server.WaitPost(() =>
            {
                var hives = server.System<MCSharedXenoHiveSystem>();
                var members = server.EntMan.AllEntityQueryEnumerator<MCHiveMemberComponent, MetaDataComponent>();
                while (members.MoveNext(out var uid, out _, out var meta))
                {
                    if (hives.IsMember(uid, hive) && meta.EntityPrototype is { } proto)
                    {
                        selected.Add(proto.ID);
                        if (proto.ID == "MCXenoDroneAI")
                        {
                            builder = uid;
                        }
                    }
                }

                if (server.EntMan.TryGetComponent<MCHivePlanComponent>(hive, out var plan))
                {
                    marked.UnionWith(plan.Sites.Keys);
                    foreach (var (site, kind) in plan.Sites)
                    {
                        if (kind == MCHiveOrder.BuildDoor)
                        {
                            doorSites.Add(site);
                        }

                        if (kind == MCHiveOrder.StockJelly)
                        {
                            jellySites.Add(site);
                        }
                    }
                }

                var structures = server.EntMan.AllEntityQueryEnumerator<MetaDataComponent, TransformComponent>();
                while (structures.MoveNext(out var meta, out var transform))
                {
                    if (transform.GridUid == map.Grid.Owner &&
                        meta.EntityPrototype?.ID == "MCWallXenoResinThick" &&
                        marked.Contains(transform.Coordinates))
                    {
                        wallBuilt = true;
                    }
                    if (meta.EntityPrototype?.ID == "MCDoorXenoResinThick" && doorSites.Contains(transform.Coordinates))
                    {
                        doorBuilt = true;
                    }
                }

                var jelly = server.EntMan.AllEntityQueryEnumerator<MCXenoResinJellyComponent, TransformComponent>();
                while (jelly.MoveNext(out var item, out _, out var transform))
                {
                    jellyStocked |= transform.ParentUid == map.Grid.Owner && hives.IsMember(item, hive) &&
                        jellySites.Any(site => server.System<SharedTransformSystem>()
                            .InRange(site, transform.Coordinates, 0.3f));
                }

                var wells = server.EntMan.AllEntityQueryEnumerator<MCXenoAcidWellComponent, TransformComponent>();
                while (wells.MoveNext(out _, out _, out var transform))
                {
                    if (marked.Any(site => site.TryDistance(server.EntMan, transform.Coordinates, out var distance) &&
                        distance < 0.5f))
                    {
                        built = true;
                    }
                }
            });
        }

        Assert.That(selected, Does.Contain("MCXenoDroneAI"));
        Assert.That(selected, Does.Contain("MCXenoDefenderAI"));
        Assert.That(marked, Is.Not.Empty);
        Assert.That(wallBuilt, Is.True, "A drone should secrete a resin wall at a planned site.");
        Assert.That(doorBuilt, Is.True, "A drone should build a supported door at its planned entrance.");
        Assert.That(jellyStocked, Is.True, "A drone should deposit its hive's resin jelly on the depot floor.");
        Assert.That(built, Is.True, "A builder should plant weeds and finish a well on a marked tile.");
        await server.WaitPost(() =>
        {
            server.EntMan.GetComponent<MCXenoHiveComponent>(hive).Configuration.Evolution.WithoutRuler = true;
            var evo = server.EntMan.GetComponent<XenoEvolutionComponent>(builder);
            server.System<XenoEvolutionSystem>().SetPoints((builder, evo), evo.Max);
        });
        var promoted = false;
        for (var i = 0; i < 40 && !promoted; i++)
        {
            await pair.RunTicksSync(10);
            await server.WaitPost(() =>
            {
                var members = server.EntMan.AllEntityQueryEnumerator<MCHiveMemberComponent, MetaDataComponent>();
                while (members.MoveNext(out var uid, out _, out var meta))
                {
                    if (meta.EntityPrototype?.ID == "MCXenoHivelordAI" &&
                        server.System<MCSharedXenoHiveSystem>().IsMember(uid, hive))
                    {
                        promoted = true;
                    }
                }
            });
        }

        await server.WaitAssertion(() =>
        {
            if (promoted)
                return;

            var evo = server.EntMan.GetComponent<XenoEvolutionComponent>(builder);
            var member = server.EntMan.GetComponent<MCHiveMemberComponent>(builder);
            var agent = server.EntMan.GetComponent<MCAIAgentComponent>(builder);
            var available = server.System<MCXenoEvolutionSystem>().GetAvailable((builder, evo));
            var action = agent.Plan.Has ? agent.Plan.CurrentAction.GetType().Name : "none";
            var busy = server.EntMan.HasComponent<ActiveDoAfterComponent>(builder);
            Assert.That(promoted, Is.True, $"Builder has {evo.Points}/{evo.Max} points and order {member.Order}, " +
                $"available castes {string.Join(", ", available)}, suggestion {member.SuggestedCaste}, " +
                $"action {action}, busy {busy}.");
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DroneRestocksJellyAfterCooldownWhilePreviousJellyRemains()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
        EntityUid hive = default;
        EntityUid drone = default;
        EntityUid ability = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -4; x <= 4; x++)
            {
                for (var y = -4; y <= 4; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            var hives = server.System<MCSharedXenoHiveSystem>();
            hive = server.EntMan.SpawnEntity("MCXenoHive", origin);
            drone = server.EntMan.SpawnEntity("MCXenoDroneAI", origin);
            hives.SetHive(drone, hive);
            hives.SetHive(server.EntMan.SpawnEntity("MCXenoWeedsNode", origin), hive);
            ability = server.System<SharedRMCActionsSystem>()
                .GetActionsWithEvent<MCXenoCreateResinJellyActionEvent>(drone).Single();
            server.System<SharedActionsSystem>().SetEnabled(ability, false);
        });

        var ticksPerSecond = server.Timing.TickRate;
        var depotReady = false;
        for (var second = 0; second < 20 && !depotReady; second++)
        {
            await pair.RunTicksSync(ticksPerSecond);
            await server.WaitPost(() =>
            {
                depotReady = server.EntMan.TryGetComponent<MCHivePlanComponent>(hive, out var plan) &&
                    plan.Sites.Values.Contains(MCHiveOrder.StockJelly);
            });
        }

        Assert.That(depotReady, Is.True);
        await server.WaitPost(() => server.System<SharedActionsSystem>().SetEnabled(ability, true));

        var jelly = new Dictionary<EntityUid, Vector2i>();
        ActionCooldown? firstCooldown = null;
        ActionCooldown? secondCooldown = null;
        var details = string.Empty;
        for (var second = 0; second < 120 && jelly.Count < 2; second++)
        {
            await pair.RunTicksSync(ticksPerSecond);
            await server.WaitPost(() =>
            {
                jelly.Clear();
                var maps = server.System<SharedMapSystem>();
                var hives = server.System<MCSharedXenoHiveSystem>();
                var items = server.EntMan.AllEntityQueryEnumerator<MCXenoResinJellyComponent, TransformComponent>();
                while (items.MoveNext(out var item, out _, out var transform))
                {
                    if (transform.ParentUid == map.Grid.Owner && hives.IsMember(item, hive))
                    {
                        jelly.Add(item, maps.TileIndicesFor(map.Grid, map.Grid.Comp, transform.Coordinates));
                    }
                }

                var cooldown = server.EntMan.GetComponent<ActionComponent>(ability).Cooldown;
                if (jelly.Count == 1)
                {
                    if (firstCooldown is null)
                    {
                        details = $"First drop at {jelly.Values.First()}, {DescribeDepot()}";
                    }

                    firstCooldown ??= cooldown;
                }

                if (jelly.Count == 2)
                {
                    secondCooldown = cooldown;
                    details = $"{details}. Both drops at {string.Join(", ", jelly.Values)}, {DescribeDepot()}";
                }

                if (second >= 110)
                {
                    var agent = server.EntMan.GetComponent<MCAIAgentComponent>(drone);
                    var member = server.EntMan.GetComponent<MCHiveMemberComponent>(drone);
                    var position = server.EntMan.GetComponent<TransformComponent>(drone).Coordinates;
                    var plasma = server.System<MCXenoPlasmaSystem>().GetPlasmaNormalized(drone);
                    var plan = server.EntMan.GetComponent<MCHivePlanComponent>(hive);
                    var sites = string.Join(", ", plan.Sites.Where(site => site.Value == MCHiveOrder.StockJelly));
                    var action = agent.Plan.Has ? agent.Plan.CurrentAction.GetType().Name : "none";
                    details = $"{server.Timing.CurTime}, cooldown {cooldown}, plasma {plasma}, depot {sites}, " +
                              $"drone {position}, order {member.Order} to {member.Destination}, action {action}";
                }

                string DescribeDepot()
                {
                    var plan = server.EntMan.GetComponent<MCHivePlanComponent>(hive);
                    var sites = string.Join(", ", plan.Sites.Where(site => site.Value == MCHiveOrder.StockJelly));
                    var agent = server.EntMan.GetComponent<MCAIAgentComponent>(drone);
                    var action = agent.Plan.Has ? agent.Plan.CurrentAction.GetType().Name : "none";
                    return $"depot {sites}, action {action}, ready {agent.Memory.StateHas("JellyReady")}, " +
                        $"at depot {agent.Memory.StateHas("JellyInRange")}";
                }
            });
        }

        Assert.That(jelly, Has.Count.EqualTo(2), details);
        Assert.That(jelly.Values.Distinct().Count(), Is.EqualTo(1), details);
        Assert.That(jelly.Values.First().LengthSquared, Is.EqualTo(1), "The depot should be beside the base center.");
        Assert.That(firstCooldown, Is.Not.Null);
        Assert.That(secondCooldown, Is.Not.Null);
        Assert.That(secondCooldown!.Value.Start, Is.GreaterThanOrEqualTo(firstCooldown!.Value.End));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DroneDropsJellyNearbyWithoutAPlannedDepot()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
        EntityUid hive = default;
        EntityUid drone = default;
        await server.WaitPost(() =>
        {
            var hives = server.System<MCSharedXenoHiveSystem>();
            hive = server.EntMan.SpawnEntity("MCXenoHive", origin);
            drone = server.EntMan.SpawnEntity("MCXenoDroneAI", origin);
            hives.SetHive(drone, hive);
        });

        var stocked = false;
        for (var i = 0; i < 40 && !stocked; i++)
        {
            await pair.RunTicksSync(10);
            await server.WaitPost(() =>
            {
                var items = server.EntMan.AllEntityQueryEnumerator<MCXenoResinJellyComponent, TransformComponent>();
                while (items.MoveNext(out var jelly, out _, out var transform))
                {
                    if (transform.ParentUid == map.Grid.Owner &&
                        server.System<MCSharedXenoHiveSystem>().IsMember(jelly, hive))
                    {
                        var position = server.EntMan.GetComponent<TransformComponent>(drone).Coordinates;
                        stocked = transform.Coordinates.TryDistance(server.EntMan, position, out var distance) &&
                            distance < 1f;
                        break;
                    }
                }
            });
        }

        Assert.That(stocked, Is.True);
        await server.WaitAssertion(() =>
        {
            if (server.EntMan.TryGetComponent<MCHivePlanComponent>(hive, out var plan))
            {
                Assert.That(plan.Sites.Values, Does.Not.Contain(MCHiveOrder.StockJelly));
            }
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task BurningXenoUsesFriendlyJellyOrResistsFire(bool friendlyJelly)
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
        EntityUid xeno = default;
        EntityUid jelly = default;
        await server.WaitPost(() =>
        {
            var entities = server.EntMan;
            var hives = server.System<MCSharedXenoHiveSystem>();
            var hive = entities.SpawnEntity("MCXenoHive", origin);
            var jellyHive = friendlyJelly ? hive : entities.SpawnEntity("MCXenoHive", origin);
            xeno = entities.SpawnEntity("MCXenoDefenderAI", origin);
            jelly = entities.SpawnEntity("MCXenoResinJelly", origin);
            hives.SetHive(xeno, hive);
            hives.SetHive(jelly, jellyHive);
            Assert.That(server.System<SharedRMCFlammableSystem>().Ignite(xeno, 1, 30, 30, igniteDamage: false),
                Is.True);
        });

        var burning = true;
        for (var i = 0; i < 40 && burning; i++)
        {
            await pair.RunTicksSync(10);
            await server.WaitPost(() => burning = server.System<SharedRMCFlammableSystem>().IsOnFire(xeno));
        }

        Assert.That(burning, Is.False);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.EntityExists(jelly), Is.EqualTo(!friendlyJelly));
            Assert.That(server.EntMan.HasComponent<MCXenoResinJellyFireproofComponent>(xeno),
                Is.EqualTo(friendlyJelly));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task AcidWellRegeneratesOneChargeEveryFortyFiveSecondsUpToThree()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid well = default;
        await server.WaitPost(() => well = server.EntMan.SpawnEntity("MCXenoAcidWell", map.GridCoords));

        var ticksPerSecond = server.Timing.TickRate;
        await CheckChargesAfter(44, 1);
        await CheckChargesAfter(2, 2);
        await CheckChargesAfter(45, 3);
        await CheckChargesAfter(45, 3);
        await pair.CleanReturnAsync();

        async Task CheckChargesAfter(int seconds, int charges)
        {
            await pair.RunTicksSync(seconds * ticksPerSecond);
            await server.WaitAssertion(() =>
                Assert.That(server.EntMan.GetComponent<MCXenoAcidWellComponent>(well).Charges, Is.EqualTo(charges)));
        }
    }

    [Test]
    public async Task DroneBuildsAWellAndExtendsWeedsDownACorridor()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid hive = default;
        EntityUid drone = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -2; x <= 14; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            hive = server.EntMan.SpawnEntity("MCXenoHive", origin);
            drone = server.EntMan.SpawnEntity("MCXenoDroneAI", origin);
            server.System<MCSharedXenoHiveSystem>().SetHive(drone, hive);
            server.EntMan.SpawnEntity("MCWallGrayRegular", new EntityCoordinates(map.Grid, -0.5f, 0.5f));
            server.EntMan.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, -1.5f, 0.5f));
        });

        var well = false;
        var expanded = false;
        var furthest = 0f;
        for (var i = 0; i < 100 && !(well && expanded); i++)
        {
            await pair.RunTicksSync(20);
            await server.WaitPost(() =>
            {
                var hives = server.System<MCSharedXenoHiveSystem>();
                var wells = server.EntMan.AllEntityQueryEnumerator<MCXenoAcidWellComponent>();
                while (wells.MoveNext(out var entity, out _))
                {
                    well |= hives.IsMember(entity, hive);
                }

                var weeds = server.EntMan.AllEntityQueryEnumerator<XenoWeedsComponent, TransformComponent>();
                while (weeds.MoveNext(out var uid, out var node, out var transform))
                {
                    if (node.IsSource && transform.GridUid == map.Grid.Owner && hives.IsMember(uid, hive))
                    {
                        furthest = Math.Max(furthest, transform.LocalPosition.X);
                    }
                }
            });
            expanded = furthest >= 7;
        }

        Assert.That(well, Is.True);
        await server.WaitAssertion(() =>
        {
            var member = server.EntMan.GetComponent<MCHiveMemberComponent>(drone);
            var agent = server.EntMan.GetComponent<MCAIAgentComponent>(drone);
            var pos = server.EntMan.GetComponent<TransformComponent>(drone).LocalPosition;
            var plan = server.EntMan.GetComponent<MCHivePlanComponent>(hive);
            var sites = string.Join(", ", plan.Sites.Select(site => $"{site.Value}@{site.Key.Position}"));
            var action = agent.Plan.Has ? agent.Plan.CurrentAction.GetType().Name : "none";
            Assert.That(expanded, Is.True, $"Last node {furthest}, drone {pos}, {member.Order} to " +
                $"{member.Destination.Position}, action {action}, sites {sites}.");
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PresetsOverrideNamedModulesAndKeepRuntimeStatePerAgent()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var pos = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var first = Spawn("MCXenoRafikAI");
            var second = Spawn("MCXenoRafikAI");
            var defender = Spawn("MCXenoDefenderAI");
            var goal = first.Goals.Single(g => g.Preconditions.GetValueOrDefault("Retreat") && g.InterruptsAction);
            Assert.That(goal.Priority, Is.EqualTo(115));
            var defenderRetreat = defender.Goals.Single(g =>
                g.InterruptsAction && g.Preconditions.GetValueOrDefault("Retreat"));
            Assert.That(defenderRetreat.Priority, Is.EqualTo(100));
            Assert.That(second.Goals.Single(g => g.InterruptsAction && g.Preconditions.GetValueOrDefault("Retreat")),
                Is.Not.SameAs(goal));
            Assert.That(first.Goals.Single(g => g.Preconditions.GetValueOrDefault("GrenadeDanger")).Priority,
                Is.GreaterThan(goal.Priority));
            var action = first.Actions.OfType<MCAIActionMoveToTarget>().Single(a => a.TargetKey == "RetreatSite");
            Assert.That(action.HoldPosition, Is.True);
            Assert.That(first.Sensors.Single(s => s.ConditionKey == "Threatened"),
                Is.Not.SameAs(second.Sensors.Single(s => s.ConditionKey == "Threatened")));
            Assert.That(Spawn("MCXenoMinionMantis").Goals.Any(g => g.InterruptsAction), Is.True);
            Assert.That(Spawn("MCXenoMinionBaneling").Goals.Any(g => g.InterruptsAction), Is.False);

            MCAIAgentComponent Spawn(string prototype) =>
                server.EntMan.GetComponent<MCAIAgentComponent>(server.EntMan.SpawnEntity(prototype, pos));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DepletedDefenderReachesFriendlyWeedsAndRegenerates()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid defender = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = 0; x <= 12; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var hive = server.EntMan.SpawnEntity("MCXenoHive", origin);
            defender = server.EntMan.SpawnEntity("MCXenoDefenderAI", origin);
            var weeds = server.EntMan.SpawnEntity("MCXenoWeedsNode", new EntityCoordinates(map.Grid, 9.5f, 0.5f));
            var hives = server.System<MCSharedXenoHiveSystem>();
            hives.SetHive(weeds, hive);
            hives.SetHive(defender, hive);
            server.System<MCXenoPlasmaSystem>().RemovePlasma(defender, 200);
        });

        var ordered = false;
        var recovered = false;
        for (var i = 0; i < 45 && !recovered; i++)
        {
            await pair.RunTicksSync(10);
            await server.WaitPost(() =>
            {
                ordered |= server.EntMan.GetComponent<MCAIAgentComponent>(defender).Memory.StateHas("Recover");
                recovered = server.System<SharedXenoWeedsSystem>().IsOnFriendlyWeeds(defender) &&
                            server.EntMan.HasComponent<XenoRestingComponent>(defender) &&
                            server.System<MCXenoPlasmaSystem>().GetPlasma(defender) >= 40;
            });
        }

        Assert.That(ordered && recovered, Is.True, "The defender must reach friendly weeds and gain plasma there.");

        EntityUid grenade = default;
        EntityCoordinates grenadeSite = default;
        await server.WaitPost(() =>
        {
            grenadeSite = server.EntMan.GetComponent<TransformComponent>(defender).Coordinates;
            grenade = server.EntMan.SpawnEntity("MCGrenadeHefaM15", grenadeSite);
            server.System<TriggerSystem>().HandleTimerTrigger(grenade, null, 4f, 10f, null, null);
        });

        var escaped = false;
        for (var i = 0; i < 16 && !escaped; i++)
        {
            await pair.RunTicksSync(5);
            await server.WaitPost(() =>
            {
                var position = server.EntMan.GetComponent<TransformComponent>(defender).Coordinates;
                escaped = !server.EntMan.HasComponent<XenoRestingComponent>(defender) &&
                          position.TryDistance(server.EntMan, grenadeSite, out var distance) && distance > 3f;
            });
        }

        Assert.That(escaped, Is.True, "An armed grenade must wake the defender even on its recovery tile.");
        await server.WaitPost(() => server.EntMan.DeleteEntity(grenade));
        await pair.CleanReturnAsync();
    }

    private static readonly string[] RangedRecoveryCastes = ["MCXenoSentinelAI", "MCXenoSpitterAI"];

    [TestCaseSource(nameof(RangedRecoveryCastes))]
    public async Task DepletedRangedXenoRecoversOnWeedsBeyondResinDoor(string prototype)
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var plasma = server.System<MCXenoPlasmaSystem>();
        EntityUid xeno = default;
        EntityUid door = default;

        EntityCoordinates At(int x) => new(map.Grid, x + 0.5f, 0.5f);

        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -16; x <= 8; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            var hive = entities.SpawnEntity("MCXenoHive", At(-13));
            xeno = entities.SpawnEntity(prototype, At(0));
            door = entities.SpawnEntity("MCDoorXenoResinThick", At(-4));
            var weeds = entities.SpawnEntity("MCXenoWeedsNode", At(-13));
            var hives = server.System<MCSharedXenoHiveSystem>();
            hives.SetHive(xeno, hive);
            hives.SetHive(door, hive);
            hives.SetHive(weeds, hive);
            entities.SpawnEntity("MCMobHuman", At(5));
            plasma.RemovePlasma(xeno, plasma.GetMaxPlasma(xeno));
        });

        var replenished = false;
        for (var i = 0; i < 90 && !replenished; i++)
        {
            await pair.RunTicksSync(10);
            await server.WaitPost(() =>
            {
                var memory = entities.GetComponent<MCAIAgentComponent>(xeno).Memory;
                replenished = memory.StateHas(MCAIFacts.Recover) &&
                              memory.StateHas(MCAIFacts.AtShelter) &&
                              entities.HasComponent<XenoRestingComponent>(xeno) &&
                              entities.GetComponent<TransformComponent>(xeno).Coordinates.X < -4f &&
                              plasma.GetPlasmaNormalized(xeno) >= 0.2f;
            });
        }

        Assert.That(replenished, Is.True, "The xeno must cross the resin door and rest on weeds to replenish plasma.");
        await server.WaitAssertion(() =>
            Assert.That(entities.GetComponent<DamageableComponent>(door).TotalDamage.Float(), Is.Zero));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DefenderKeepsFightingTwoMarinesAtHalfHealthEvenWithLowPlasma()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid defender = default;
        EntityUid hostile = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -16; x <= 8; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            defender = server.EntMan.SpawnEntity("MCXenoDefenderAI", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            hostile = server.EntMan.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, 6.5f, 0.5f));
            server.EntMan.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, 8.5f, 0.5f));
            var site = new EntityCoordinates(map.Grid, -12.5f, 0.5f);
            var hive = server.EntMan.SpawnEntity("MCXenoHive", site);
            var weeds = server.EntMan.SpawnEntity("MCXenoWeedsNode", site);
            var hives = server.System<MCSharedXenoHiveSystem>();
            hives.SetHive(defender, hive);
            hives.SetHive(weeds, hive);
            server.System<MCXenoPlasmaSystem>().RemovePlasma(defender, 200);
            var hit = server.System<MCXenoHealSystem>().GetHealthAlive(defender) * 0.5f;
            server.System<DamageableSystem>().TryChangeDamage(defender,
                new DamageSpecifier { DamageDict = { ["MCBrute"] = hit } }, ignoreResistances: true, origin: hostile);
        });

        for (var i = 0; i < 30; i++)
        {
            await pair.RunTicksSync(5);
            await server.WaitAssertion(() =>
            {
                var memory = server.EntMan.GetComponent<MCAIAgentComponent>(defender).Memory;
                Assert.That(memory.StateHas(MCAIFacts.Retreat), Is.False);
                Assert.That(memory.StateHas(MCAIFacts.Recover), Is.False,
                    $"Tick batch {i}, enemy detected: {memory.StateHas(MCAIFacts.Enemy)}.");
            });
        }

        await server.WaitAssertion(() =>
            Assert.That(server.EntMan.GetComponent<DamageableComponent>(hostile).TotalDamage.Float(), Is.Positive));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task WoundedDefenderWithdrawsFromBarricadeAndLarvaAvoidsDistantSentry()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid defender = default;
        EntityUid larva = default;
        EntityUid barricade = default;
        EntityUid bait = default;
        EntityUid turret = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var y = 0; y <= 13; y++)
            {
                maps.SetTile(map.Grid, new Vector2i(0, y), map.Tile.Tile);
            }

            barricade = server.EntMan.SpawnEntity("MCBarricadeMetal", new EntityCoordinates(map.Grid, 0.5f, 3.5f));
        });
        await pair.RunTicksSync(45);
        await server.WaitPost(() =>
        {
            bait = server.EntMan.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, 0.5f, 7.5f));
            defender = server.EntMan.SpawnEntity("MCXenoDefenderAI", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
        });

        var attacked = false;
        for (var i = 0; i < 60 && !attacked; i++)
        {
            await pair.RunTicksSync(5);
            await server.WaitPost(() =>
                attacked = server.EntMan.GetComponent<DamageableComponent>(barricade).TotalDamage > 0);
        }

        await server.WaitAssertion(() =>
        {
            var agent = server.EntMan.GetComponent<MCAIAgentComponent>(defender);
            var position = server.EntMan.GetComponent<TransformComponent>(defender).LocalPosition;
            var action = agent.Plan.Has ? agent.Plan.CurrentAction.GetType().Name : "none";
            Assert.That(attacked, Is.True,
                $"Defender at {position}, action {action}, enemy {agent.Memory.StateHas("Enemy")}.");
        });
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var y = -18; y < 0; y++)
            {
                maps.SetTile(map.Grid, new Vector2i(0, y), map.Tile.Tile);
            }

            server.EntMan.DeleteEntity(bait);
            turret = server.EntMan.SpawnEntity("MCSentrySniperDeployed", new EntityCoordinates(map.Grid, 0.5f, 9.5f));
            var grass = new EntityCoordinates(map.Grid, 0.5f, -10.5f);
            var hive = server.EntMan.SpawnEntity("MCXenoHive", grass);
            server.System<MCSharedXenoHiveSystem>().SetHive(defender, hive);
            server.System<MCSharedXenoHiveSystem>().SetHive(server.EntMan.SpawnEntity("MCXenoWeedsNode", grass), hive);
            larva = server.EntMan.SpawnEntity("MCXenoRafikAI", new EntityCoordinates(map.Grid, 0.5f, -3.5f));
            var hit = server.System<MCXenoHealSystem>().GetHealthAlive(defender) * 0.56f;
            server.System<DamageableSystem>().TryChangeDamage(defender,
                new DamageSpecifier { DamageDict = { ["MCBrute"] = hit } }, ignoreResistances: true, origin: turret);
        });

        var fled = false;
        var avoided = false;
        for (var i = 0; i < 30 && !(fled && avoided); i++)
        {
            await pair.RunTicksSync(5);
            await server.WaitPost(() =>
            {
                fled |= server.EntMan.GetComponent<MCAIAgentComponent>(defender).Memory.StateHas("Retreat") &&
                        server.EntMan.GetComponent<TransformComponent>(defender).LocalPosition.Y < -1.5f;
                avoided |= server.EntMan.TryGetComponent<MCAIAgentComponent>(larva, out var agent) &&
                           agent.Memory.StateHas("Retreat") &&
                           server.EntMan.GetComponent<TransformComponent>(larva).LocalPosition.Y < -5.5f;
            });
        }

        var resting = false;
        for (var i = 0; i < 50 && !resting; i++)
        {
            await pair.RunTicksSync(5);
            await server.WaitPost(() => resting = server.System<SharedXenoWeedsSystem>().IsOnFriendlyWeeds(defender) &&
                server.EntMan.HasComponent<XenoRestingComponent>(defender));
        }

        Assert.That(resting, Is.True, "The wounded defender should reach and rest on the sheltered weed bed.");
        Assert.That(fled, Is.True);
        Assert.That(avoided, Is.True);

        for (var i = 0; i < 25; i++)
        {
            await pair.RunTicksSync(1);
            await server.WaitAssertion(() =>
                Assert.That(server.EntMan.HasComponent<XenoRestingComponent>(defender), Is.True));
        }

        var restingPosition = 0f;
        await server.WaitPost(() =>
        {
            server.EntMan.DeleteEntity(turret);
            var heal = server.System<MCXenoHealSystem>();
            heal.Heal(defender, heal.GetHealthAlive(defender));
            restingPosition = server.EntMan.GetComponent<TransformComponent>(defender).LocalPosition.Y;
            server.EntMan.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, 0.5f, restingPosition + 4f));
        });

        var resumed = false;
        for (var i = 0; i < 24 && !resumed; i++)
        {
            await pair.RunTicksSync(5);
            await server.WaitPost(() =>
            {
                var agent = server.EntMan.GetComponent<MCAIAgentComponent>(defender);
                var y = server.EntMan.GetComponent<TransformComponent>(defender).LocalPosition.Y;
                resumed = !server.EntMan.HasComponent<XenoRestingComponent>(defender) &&
                          !agent.Memory.StateHas("Retreat") && !agent.Memory.StateHas("Recover") &&
                          y > restingPosition + 1f;
            });
        }

        Assert.That(resumed, Is.True, "The recovered defender should stand and close on the new enemy.");
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task LarvaKeepsRetreatingUntilItClearsTheThreatInOpenGround()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid larva = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -16; x <= 4; x++)
            {
                for (var y = -2; y <= 2; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            server.EntMan.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, 3.5f, 0.5f));
            larva = server.EntMan.SpawnEntity("MCXenoRafikAI", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
        });

        var distance = 0f;
        for (var i = 0; i < 70 && distance < 17f; i++)
        {
            await pair.RunTicksSync(5);
            await server.WaitPost(() => distance = 3.5f -
                server.EntMan.GetComponent<TransformComponent>(larva).LocalPosition.X);
        }

        Assert.That(distance, Is.GreaterThanOrEqualTo(17f));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DroneInterruptsConstructionToTreatAnInjuredAlly()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid drone = default;
        EntityUid hive = default;
        EntityUid salve = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -4; x <= 4; x++)
            {
                for (var y = -4; y <= 4; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var hives = server.System<MCSharedXenoHiveSystem>();
            hive = server.EntMan.SpawnEntity("MCXenoHive", origin);
            drone = server.EntMan.SpawnEntity("MCXenoDroneAI", origin);
            hives.SetHive(drone, hive);
            hives.SetHive(server.EntMan.SpawnEntity("MCXenoWeedsNode", origin), hive);
            salve = server.System<SharedRMCActionsSystem>()
                .GetActionsWithEvent<MCXenoAcidicSlaveActionEvent>(drone).Single();
        });

        Content.Shared.DoAfter.DoAfter construction = null;
        for (var i = 0; i < 120 && construction is null; i++)
        {
            await pair.RunTicksSync(10);
            await server.WaitPost(() =>
            {
                if (!server.EntMan.TryGetComponent<DoAfterComponent>(drone, out var pending))
                    return;

                construction = pending.DoAfters.Values.FirstOrDefault(task => !task.Cancelled && !task.Completed &&
                    task.Args.Event is XenoSecreteStructureDoAfterEvent);
                if (construction is null)
                    return;

                var position = server.EntMan.GetComponent<TransformComponent>(drone).Coordinates;
                var patient = server.EntMan.SpawnEntity("MCXenoDrone", position);
                server.System<MCSharedXenoHiveSystem>().SetHive(patient, hive);
                server.System<DamageableSystem>().TryChangeDamage(patient,
                    new DamageSpecifier { DamageDict = { ["MCBrute"] = 160 } }, ignoreResistances: true);
            });
        }

        Assert.That(construction, Is.Not.Null, "The drone should start building before the wounded ally appears.");
        var treated = false;
        for (var i = 0; i < 30 && !treated; i++)
        {
            await pair.RunTicksSync(10);
            await server.WaitPost(() =>
                treated = server.EntMan.GetComponent<ActionComponent>(salve).Cooldown is not null);
        }

        await server.WaitAssertion(() => Assert.That(construction!.Cancelled, Is.True));
        Assert.That(treated, Is.True);
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DroneChoosesPheromonesForInjuryAndCombatAndPreservesPlasma()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid drone = default;
        EntityUid ally = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -12; x <= 12; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var hive = server.EntMan.SpawnEntity("MCXenoHive", origin);
            drone = server.EntMan.SpawnEntity("MCXenoDroneAI", origin);
            ally = server.EntMan.SpawnEntity("MCXenoDrone", new EntityCoordinates(map.Grid, -4.5f, 0.5f));
            var hives = server.System<MCSharedXenoHiveSystem>();
            hives.SetHive(drone, hive);
            hives.SetHive(ally, hive);
            Injure(ally);
        });

        await WaitForPheromones(XenoPheromones.Recovery);
        await server.WaitAssertion(() =>
            Assert.That(server.EntMan.HasComponent<XenoRecoveryPheromonesComponent>(ally), Is.True));
        await server.WaitPost(() => server.EntMan.DeleteEntity(ally));
        await WaitForPheromones(null);

        EntityUid marine = default;
        await server.WaitPost(() =>
        {
            marine = server.EntMan.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, 5.5f, 0.5f));
            ally = server.EntMan.SpawnEntity("MCXenoDrone", server.EntMan.GetComponent<TransformComponent>(drone)
                .Coordinates);
            var hives = server.System<MCSharedXenoHiveSystem>();
            hives.SetHive(ally, hives.GetHive(drone)!.Value.Owner);
            Injure(ally, 220);
        });
        await WaitForPheromones(XenoPheromones.Warding);
        await server.WaitPost(() =>
        {
            server.EntMan.DeleteEntity(ally);
            Injure(drone, 175, marine);
        });
        await WaitForPheromones(XenoPheromones.Frenzy);
        await server.WaitAssertion(() =>
            Assert.That(server.EntMan.GetComponent<MCAIAgentComponent>(drone).Memory.StateHas("Retreat"), Is.True));
        await server.WaitPost(() => Injure(drone, 45, marine));
        await WaitForPheromones(XenoPheromones.Warding);

        await server.WaitPost(() => server.EntMan.DeleteEntity(marine));
        await WaitForPheromones(XenoPheromones.Recovery);
        await server.WaitPost(() => server.System<MCXenoPlasmaSystem>().RemovePlasma(drone, 1000));
        await WaitForPheromones(null);
        await pair.CleanReturnAsync();

        void Injure(EntityUid uid, int amount = 130, EntityUid? source = null)
        {
            server.System<DamageableSystem>().TryChangeDamage(uid,
                new DamageSpecifier { DamageDict = { ["MCBrute"] = amount } },
                ignoreResistances: true, origin: source);
        }

        async Task WaitForPheromones(XenoPheromones? expected)
        {
            XenoPheromones? actual = null;
            for (var i = 0; i < 30; i++)
            {
                await pair.RunTicksSync(10);
                await server.WaitPost(() =>
                    actual = server.EntMan.TryGetComponent<XenoActivePheromonesComponent>(drone, out var aura)
                        ? aura.Pheromones
                        : null);
                if (actual == expected)
                    return;
            }

            Assert.That(actual, Is.EqualTo(expected));
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task DroneApproachesAndTreatsAnInjuredHiveMemberWhileAnotherBurns(bool cancelFirstHeal)
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid patient = default;
        EntityUid doctor = default;
        EntityUid salve = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = 0; x < 7; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            var start = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var hive = server.EntMan.SpawnEntity("MCXenoHive", start);
            var hives = server.System<MCSharedXenoHiveSystem>();
            patient = server.EntMan.SpawnEntity("MCXenoDrone", new EntityCoordinates(map.Grid, 4.5f, 0.5f));
            var burning = server.EntMan.SpawnEntity("MCXenoDrone", start);
            doctor = server.EntMan.SpawnEntity("MCXenoDroneAI", start);
            hives.SetHive(patient, hive);
            hives.SetHive(burning, hive);
            hives.SetHive(doctor, hive);
            var plasma = server.System<MCXenoPlasmaSystem>();
            plasma.RemovePlasma(doctor, plasma.GetPlasma(doctor) - 200f);
            var damage = server.System<DamageableSystem>();
            damage.TryChangeDamage(patient,
                new DamageSpecifier { DamageDict = { ["MCBrute"] = 120 } }, ignoreResistances: true);
            damage.TryChangeDamage(burning,
                new DamageSpecifier { DamageDict = { ["MCBrute"] = 160 } }, ignoreResistances: true);
            var flammable = server.System<SharedRMCFlammableSystem>();
            Assert.That(flammable.Ignite(burning, 1, 20, 20, igniteDamage: false), Is.True);
            salve = server.System<SharedRMCActionsSystem>()
                .GetActionsWithEvent<MCXenoAcidicSlaveActionEvent>(doctor).Single();
        });

        if (cancelFirstHeal)
        {
            var cancelled = false;
            for (var i = 0; i < 75 && !cancelled; i++)
            {
                await pair.RunTicksSync(2);
                await server.WaitPost(() =>
                {
                    var doAfter = server.System<SharedDoAfterSystem>();
                    if (doAfter.GetRunningDoAfter(doctor) is not { Args.Event: MCXenoAcidicSlaveDoAfterEvent } heal)
                        return;

                    doAfter.Cancel(doctor, heal.Index);
                    cancelled = true;
                });
            }

            Assert.That(cancelled, Is.True, "The first attempt should start a timed heal.");
            await pair.RunTicksSync(server.Timing.TickRate);
            await server.WaitAssertion(() =>
            {
                Assert.That(server.System<SharedDoAfterSystem>().GetRunningDoAfter(doctor)?.Args.Event,
                    Is.Not.InstanceOf<MCXenoAcidicSlaveDoAfterEvent>());
                Assert.That(server.EntMan.GetComponent<ActionComponent>(salve).Cooldown, Is.Null);
            });
        }

        var treated = false;
        for (var i = 0; i < 35 && !treated; i++)
        {
            await pair.RunTicksSync(10);
            await server.WaitPost(() =>
                treated = server.EntMan.GetComponent<ActionComponent>(salve).Cooldown is not null);
        }

        await server.WaitAssertion(() =>
        {
            var plasma = server.System<MCXenoPlasmaSystem>().GetPlasma(doctor);
            var memory = server.EntMan.GetComponent<MCAIAgentComponent>(doctor).Memory;
            Assert.That(treated, Is.True,
                $"Doctor plasma: {plasma}, heal ready: {memory.StateHas("HealReady")}, " +
                $"wounded ally: {memory.StateHas("WoundedAlly")}, recovering: {memory.StateHas("Recover")}");
            Assert.That(server.EntMan.GetComponent<DamageableComponent>(patient).TotalDamage.Float(),
                Is.LessThanOrEqualTo(75f));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HiveMemberCanActOnAnAllysSightingAroundACorner()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid scout = default;
        EntityUid listener = default;
        EntityUid human = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -2; x <= 9; x++)
            {
                for (var y = -2; y <= 2; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            var start = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var hives = server.System<MCSharedXenoHiveSystem>();
            var hive = server.EntMan.SpawnEntity("MCXenoHive", start);
            server.EntMan.SpawnEntity("MCWallLvRock", new EntityCoordinates(map.Grid, 2.5f, 0.5f));
            human = server.EntMan.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, 8.5f, 0.5f));
            scout = server.EntMan.SpawnEntity("MCXenoSentinelAI", new EntityCoordinates(map.Grid, 4.5f, 0.5f));
            listener = server.EntMan.SpawnEntity("MCXenoRunnerAI", start);
            hives.SetHive(scout, hive);
            hives.SetHive(listener, hive);
        });

        var shared = false;
        for (var i = 0; i < 30 && !shared; i++)
        {
            await pair.RunTicksSync(2);
            await server.WaitPost(() =>
            {
                var memory = server.EntMan.GetComponent<MCAIAgentComponent>(listener).Memory;
                var interaction = server.System<Content.Shared.Interaction.SharedInteractionSystem>();
                var visible = interaction.InRangeUnobstructed(listener, new EntityCoordinates(human, 0, 0), 14f,
                    Content.Shared.Physics.CollisionGroup.Impassable, other => other == human);
                shared = !visible && memory.ContainerTryGet<EntityUid>("hostile", out var target) && target == human;
            });
        }

        Assert.That(shared, Is.True, "The listener should acquire the enemy before it can see it directly.");
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HiveSharesAnAttackTargetWhileLarvaMovesAway()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        EntityUid larva = default;
        EntityUid human = default;
        EntityUid first = default;
        EntityUid second = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -8; x <= 10; x++)
            {
                for (var y = -3; y <= 3; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            var hive = server.EntMan.SpawnEntity("MCXenoHive", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            var hives = server.System<MCSharedXenoHiveSystem>();
            first = SpawnMember("MCXenoSentinelAI", -1, -1);
            second = SpawnMember("MCXenoDroneAI", -1, 1);
            larva = SpawnMember("MCXenoRafikAI", 0, 0);
            human = server.EntMan.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, 5.5f, 0.5f));

            EntityUid SpawnMember(string prototype, int x, int y)
            {
                var uid = server.EntMan.SpawnEntity(prototype, new EntityCoordinates(map.Grid, x + 0.5f, y + 0.5f));
                hives.SetHive(uid, hive);
                return uid;
            }
        });

        var retreated = false;
        var shared = false;
        var fired = false;
        var moved = false;
        for (var i = 0; i < 30 && !(retreated && moved && shared && fired); i++)
        {
            await pair.RunTicksSync(5);
            await server.WaitPost(() =>
            {
                fired |= server.EntMan.TryGetComponent<MCXenoSpitComponent>(first, out var spit) &&
                    spit.NextShot > TimeSpan.Zero;
                retreated |= server.EntMan.GetComponent<MCAIAgentComponent>(larva).Memory.StateHas("Retreat");
                var firstMemory = server.EntMan.GetComponent<MCAIAgentComponent>(first).Memory;
                var secondMemory = server.EntMan.GetComponent<MCAIAgentComponent>(second).Memory;
                shared |= firstMemory.ContainerTryGet<EntityUid>("hostile", out var firstTarget) &&
                          firstTarget == human &&
                          secondMemory.ContainerTryGet<EntityUid>("hostile", out var secondTarget) &&
                          secondTarget == human;
                moved |= retreated && server.EntMan.GetComponent<TransformComponent>(larva).LocalPosition.X < -0.5f;
            });
        }

        Assert.That(fired, Is.True, "The sentinel should select its spit and fire from range.");
        Assert.That(shared, Is.True);
        Assert.That(retreated, Is.True);
        Assert.That(moved, Is.True);
        await pair.CleanReturnAsync();
    }
}
