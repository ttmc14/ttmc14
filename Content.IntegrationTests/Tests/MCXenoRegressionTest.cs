using System;
using System.Collections.Generic;
using System.Linq;
using Content.Server._MC.AI;
using Content.Server._MC.AI.Actions;
using Content.Server._MC.AI.Sensors.Xeno;
using Content.Shared._MC.Engineering.Sentries.Components;
using Content.Server._MC.Xeno.Hive.Planning;
using Content.Server.NPC.Components;
using Content.Server.NPC.Pathfinding;
using Content.Server.NPC.Systems;
using Content.Shared.CCVar;
using Content.Shared.Movement.Components;
using Content.Shared._MC.Xeno.Abilities.Boiler.CreateBomb;
using Content.Shared._MC.Xeno.Abilities.Warlock.PsyCrush;
using Content.Shared._MC.Xeno.Abilities.Warlock.Shield.Components;
using Content.Shared._MC.Xeno.Abilities.Widow.Order;
using Content.Shared._MC.Xeno.Abilities.Widow.Summon;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._MC.Xeno.Spit;
using Content.Shared._RMC14.Xenonids.Weeds;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared._MC.AI;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly.Components;
using Content.Shared._MC.Xeno.Heal;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._RMC14.Atmos;
using Content.Shared._RMC14.Xenonids;
using Content.Shared._RMC14.Xenonids.Evolution;
using Content.Shared.Actions;
using Content.Shared.Atmos.Components;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.NPC;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests;

[TestFixture]
public sealed class MCXenoRegressionTest
{
    private static PoolSettings Settings => new() { Map = "MCTalos", Dirty = true };

    [Test]
    public async Task RangedCastesKeepTheirDistanceDuringCooldown()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        EntityUid warriorTarget = default;
        var lanes = new List<(string Prototype, EntityUid Xeno, EntityUid Target, float Min, float Max)>();
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            var actions = server.System<SharedActionsSystem>();
            var hives = server.System<MCSharedXenoHiveSystem>();
            var cooldown = TimeSpan.FromSeconds(30);
            Spawn("MCXenoBoilerAI");
            Spawn("MCXenoBoilerSmokerAI", 9, 8.5f, 9.5f);
            Spawn("MCXenoBoilerAI", 2, 3.5f, 7f);
            Spawn("MCXenoSentinelAI", min: 5.5f);
            Spawn("MCXenoSentinelRetrogradeAI", min: 5.5f);
            Spawn("MCXenoSpitterAI", 9);
            Spawn("MCXenoPraetorianAI");
            Spawn("MCXenoWarlockAI", 9, 4.5f, 6f);
            Spawn("MCXenoHivelordAI");
            Spawn("MCXenoQueenAI");
            Spawn("MCXenoShrikeAI");
            Spawn("MCXenoMinionScorpion");
            Spawn("MCXenoForgerAI");
            Spawn("MCXenoWidowAI");
            warriorTarget = Spawn("MCXenoWarriorAI");

            EntityUid Spawn(string prototype, int distance = 5, float min = 4.5f, float max = 7f)
            {
                var row = lanes.Count * 40;
                for (var x = -6; x <= 10; x++)
                {
                    for (var y = row - 1; y <= row + 1; y++)
                    {
                        maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                    }
                }

                EntityCoordinates At(int x) => new(map.Grid, x + 0.5f, row + 0.5f);
                var hive = entities.SpawnEntity("MCXenoHive", At(-5));
                var target = entities.SpawnEntity("MCMobHuman", At(distance));
                var xeno = entities.SpawnEntity(prototype, At(0));
                hives.SetHive(xeno, hive);
                foreach (var action in actions.GetActions(xeno))
                {
                    actions.SetCooldown(action, cooldown);
                }

                if (entities.TryGetComponent<MCXenoSpitComponent>(xeno, out var spit))
                {
                    spit.NextShot = server.Timing.CurTime + cooldown;
                    entities.Dirty(xeno, spit);
                }

                if (prototype != "MCXenoWarriorAI")
                {
                    lanes.Add((prototype, xeno, target, min, max));
                }

                return target;
            }
        });

        for (var i = 0; i < 30; i++)
        {
            await pair.RunTicksSync(5);
            await server.WaitAssertion(() =>
            {
                foreach (var (prototype, xeno, target, min, _) in lanes)
                {
                    var distance = Distance(xeno, target);
                    Assert.That(distance, Is.GreaterThanOrEqualTo(1.9f), prototype);
                    var agent = entities.GetComponent<MCAIAgentComponent>(xeno);
                    if (agent.Plan.Has &&
                        agent.Plan.CurrentAction is MCAIActionMoveToTarget { TargetKey: "hostile" } move)
                    {
                        Assert.That(move.Range, Is.GreaterThanOrEqualTo(min), prototype);
                    }
                }
            });
        }

        await server.WaitAssertion(() =>
        {
            foreach (var (prototype, xeno, target, min, max) in lanes)
            {
                var agent = entities.GetComponent<MCAIAgentComponent>(xeno);
                Assert.That(agent.Memory.StateHas("Enemy"), Is.True, prototype);
                Assert.That(Distance(xeno, target), Is.InRange(min, max), prototype);
                Assert.That(entities.GetComponent<DamageableComponent>(target).TotalDamage.Float(), Is.Zero, prototype);
            }

            var damage = entities.GetComponent<DamageableComponent>(warriorTarget).TotalDamage.Float();
            Assert.That(damage, Is.Positive, "A melee fighter should still chase and attack.");
        });

        float Distance(EntityUid xeno, EntityUid target)
        {
            var from = entities.GetComponent<TransformComponent>(xeno).LocalPosition;
            var to = entities.GetComponent<TransformComponent>(target).LocalPosition;
            return (from - to).Length();
        }

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DepletedXenosLeaveCombatForWeedsAndRespectRegenLimits()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var plasma = server.System<MCXenoPlasmaSystem>();
        var lanes = new List<EntityUid>();
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            var hives = server.System<MCSharedXenoHiveSystem>();
            foreach (var prototype in new[] { "MCXenoSentinelAI", "MCXenoDefenderAI", "MCXenoGorgerAI" })
            {
                var row = lanes.Count * 40;
                for (var x = -12; x <= 6; x++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, row), map.Tile.Tile);
                }

                EntityCoordinates At(int x) => new(map.Grid, x + 0.5f, row + 0.5f);
                var hive = entities.SpawnEntity("MCXenoHive", At(-10));
                hives.SetHive(entities.SpawnEntity("MCXenoWeedsNode", At(-10)), hive);
                entities.SpawnEntity("MCMobHuman", At(5));
                var xeno = entities.SpawnEntity(prototype, At(0));
                hives.SetHive(xeno, hive);
                plasma.RemovePlasma(xeno, plasma.GetPlasma(xeno));
                lanes.Add(xeno);
            }
        });

        await pair.RunTicksSync(135);
        await server.WaitAssertion(() =>
        {
            foreach (var xeno in lanes)
            {
                var memory = entities.GetComponent<MCAIAgentComponent>(xeno).Memory;
                var position = entities.GetComponent<TransformComponent>(xeno).LocalPosition;
                Assert.That(position.X, Is.LessThan(-5f), xeno.ToString());
                Assert.That(plasma.GetPlasma(xeno), Is.Positive, xeno.ToString());
                Assert.That(memory.StateHas("AtShelter"), Is.True, xeno.ToString());
                Assert.That(memory.StateHas("Resting"), Is.True, xeno.ToString());
                plasma.RegenPlasma(xeno, plasma.GetWeedRegenLimit(xeno) - plasma.GetPlasma(xeno));
            }
        });

        await pair.RunTicksSync(30);
        await server.WaitAssertion(() =>
        {
            foreach (var xeno in lanes)
            {
                var memory = entities.GetComponent<MCAIAgentComponent>(xeno).Memory;
                Assert.That(memory.StateHas("PlasmaRecovery"), Is.False, xeno.ToString());
                Assert.That(memory.StateHas("Resting"), Is.False, xeno.ToString());
            }
        });

        await pair.CleanReturnAsync();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task WarlockExpandsOrbAndReleasesShield(bool deleteGridDuringExpansion)
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        EntityUid warlock = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -3; x <= 10; x++)
            {
                for (var y = -5; y <= 5; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            EntityCoordinates At(int x) => new(map.Grid, x + 0.5f, 0.5f);
            warlock = entities.SpawnEntity("MCXenoWarlockAI", At(0));
            server.System<MCSharedXenoHiveSystem>().SetHive(warlock, entities.SpawnEntity("MCXenoHive", At(-3)));
            entities.SpawnEntity("MCMobHuman", At(5));
        });

        var radius = 0;
        var shieldTicks = 0;
        for (var i = 0; i < 100; i++)
        {
            await pair.RunTicksSync(3);
            await server.WaitPost(() =>
            {
                if (entities.TryGetComponent<MCXenoPsyCrushActiveComponent>(warlock, out var orb))
                {
                    radius = Math.Max(radius, orb.CurrentRadius);
                }

                if (entities.HasComponent<MCXenoShieldActiveComponent>(warlock))
                {
                    shieldTicks += 3;
                }
            });

            if (deleteGridDuringExpansion && radius > 0)
            {
                await server.WaitPost(() => entities.DeleteEntity(map.Grid));
                await pair.CleanReturnAsync();
                return;
            }
        }

        await server.WaitAssertion(() =>
        {
            Assert.That(deleteGridDuringExpansion, Is.False, "The orb never appeared.");
            Assert.That(radius, Is.EqualTo(entities.GetComponent<MCXenoPsyCrushComponent>(warlock).MaxExpansions));
            Assert.That(shieldTicks, Is.GreaterThan(30));
            Assert.That(entities.HasComponent<MCXenoShieldActiveComponent>(warlock), Is.False);
            Assert.That(entities.GetComponent<TransformComponent>(warlock).Anchored, Is.False);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SentinelCountersAtContactAndForgerIgnitesBeforeCharging()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        EntityUid sentinel = default;
        EntityUid forger = default;
        EntityUid target = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            sentinel = Spawn("MCXenoSentinelAI", 0, 1, out target);
            forger = Spawn("MCXenoForgerAI", 40, 6, out _);

            EntityUid Spawn(string prototype, int row, int distance, out EntityUid human)
            {
                for (var x = -8; x <= 10; x++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, row), map.Tile.Tile);
                }

                EntityCoordinates At(int x) => new(map.Grid, x + 0.5f, row + 0.5f);
                var xeno = entities.SpawnEntity(prototype, At(0));
                server.System<MCSharedXenoHiveSystem>().SetHive(xeno, entities.SpawnEntity("MCXenoHive", At(-6)));
                human = entities.SpawnEntity("MCMobHuman", At(distance));
                return xeno;
            }
        });

        await pair.RunTicksSync(120);
        await server.WaitAssertion(() =>
        {
            bool Used(EntityUid uid, string id) => server.System<SharedActionsSystem>().GetActions(uid)
                .Any(action => action.Comp.Cooldown != null &&
                    entities.GetComponent<MetaDataComponent>(action).EntityPrototype?.ID == id);

            Assert.That(Used(sentinel, "MCActionXenoToxicSlash"), Is.True);
            Assert.That(entities.GetComponent<DamageableComponent>(target).TotalDamage.Float(), Is.Positive);
            Assert.That(entities.GetComponent<TransformComponent>(sentinel).LocalPosition.X, Is.LessThan(-3.9f));
            Assert.That(Used(forger, "MCActionXenoFireball"), Is.True);
            Assert.That(Used(forger, "MCActionXenoWhirlwind"), Is.True);
            Assert.That(Used(forger, "MCActionXenoFirecharge"), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BoilerPreparesAndUsesAGlobAgainstADistantTarget()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        EntityUid boiler = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -1; x <= 10; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            boiler = entities.SpawnEntity("MCXenoBoilerAI", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            entities.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, 9.5f, 0.5f));
            var actions = server.System<SharedActionsSystem>();
            var bombard = actions.GetActions(boiler).Single(action =>
                entities.GetComponent<MetaDataComponent>(action.Owner).EntityPrototype?.ID == "MCActionXenoBombard");
            actions.SetCooldown(bombard, TimeSpan.FromSeconds(3));
        });

        await pair.RunTicksSync(60);
        await server.WaitAssertion(() =>
        {
            var agent = entities.GetComponent<MCAIAgentComponent>(boiler);
            Assert.That(agent.Memory.StateHas("SiegeRange"), Is.True);
            Assert.That(agent.Memory.StateHas("SprayRange"), Is.False);
        });

        var prepared = false;
        var fired = false;
        for (var i = 0; i < 60 && !fired; i++)
        {
            await pair.RunTicksSync(10);
            await server.WaitPost(() =>
            {
                var glob = entities.GetComponent<MCXenoGlobComponent>(boiler);
                prepared |= glob.Count > 0;
                fired = prepared && glob.Count == 0 && glob.SelectedEntry is not null;
            });
        }

        Assert.That(prepared, Is.True, "The Boiler should produce ammunition before trying to fire.");
        Assert.That(fired, Is.True, "The Boiler should finish digging and use its prepared glob.");
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SpitterExtinguishesBurningHiveMember()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var fire = server.System<SharedRMCFlammableSystem>();
        EntityUid ally = default;
        await server.WaitAssertion(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -1; x <= 6; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            var hives = server.System<MCSharedXenoHiveSystem>();
            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var hive = entities.SpawnEntity("MCXenoHive", origin);
            var spitter = entities.SpawnEntity("MCXenoSpitterAI", origin);
            ally = entities.SpawnEntity("MCXenoDrone", new EntityCoordinates(map.Grid, 2.5f, 0.5f));
            hives.SetHive(spitter, hive);
            hives.SetHive(ally, hive);
            fire.Ignite(ally, 1, 30, 30, igniteDamage: false);
            Assert.That(fire.IsOnFire(ally), Is.True);
        });

        await pair.RunTicksSync(100);
        await server.WaitAssertion(() => Assert.That(fire.IsOnFire(ally), Is.False));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task EveryTieredCasteHasAnActiveAIProfile()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var factory = entities.ComponentFactory;
            var tiers = new HashSet<int>();
            foreach (var caste in server.ProtoMan.EnumeratePrototypes<EntityPrototype>())
            {
                if (caste.Abstract || !caste.ID.StartsWith("MCXeno", StringComparison.Ordinal) ||
                    !caste.TryGetComponent(out XenoComponent body, factory) || body.Tier < 0 ||
                    caste.TryGetComponent(out MCAIAgentComponent _, factory))
                    continue;

                var profile = caste.ID + "AI";
                var uid = entities.SpawnEntity(profile, map.GridCoords);
                var xeno = entities.GetComponent<XenoComponent>(uid);
                var agent = entities.GetComponent<MCAIAgentComponent>(uid);
                Assert.That(xeno.Tier, Is.EqualTo(body.Tier), profile);
                Assert.That(xeno.Role, Is.EqualTo(body.Role), profile);
                Assert.That(entities.HasComponent<ActiveNPCComponent>(uid), Is.True, profile);
                Assert.That(agent.Goals, Is.Not.Empty, profile);
                Assert.That(agent.Actions, Is.Not.Empty, profile);
                Assert.That(agent.Sensors, Is.Not.Empty, profile);
                tiers.Add(body.Tier);
                entities.DeleteEntity(uid);
            }

            Assert.That(tiers, Is.SupersetOf(new[] { 0, 1, 2, 3, 4 }));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task QueenCanShutDownBeforeOrAfterHerHive()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var hives = server.System<MCSharedXenoHiveSystem>();
            var hive = entities.SpawnEntity("MCXenoHive", map.GridCoords);
            var queen = entities.SpawnEntity("MCXenoQueenAI", map.GridCoords);
            hives.SetHive(queen, hive);
            Assert.That(hives.HasRuler(hive), Is.True);
            entities.DeleteEntity(queen);
            Assert.That(hives.HasRuler(hive), Is.False);

            var successor = entities.SpawnEntity("MCXenoQueenAI", map.GridCoords);
            hives.SetHive(successor, hive);
            Assert.That(hives.HasRuler(hive), Is.True);
            entities.DeleteEntity(hive);
            entities.DeleteEntity(successor);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ProfilesUseAvailableActions()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var actions = server.System<SharedActionsSystem>();
            var count = 0;
            foreach (var proto in server.ProtoMan.EnumeratePrototypes<EntityPrototype>())
            {
                if (proto.Abstract || !proto.ID.StartsWith("MCXeno", StringComparison.Ordinal) ||
                    !proto.TryGetComponent(out MCAIAgentComponent _, entities.ComponentFactory))
                    continue;

                var uid = entities.SpawnEntity(proto.ID, map.GridCoords);
                var agent = entities.GetComponent<MCAIAgentComponent>(uid);
                Assert.That(entities.HasComponent<ActiveNPCComponent>(uid), Is.True, proto.ID);
                var buttons = actions.GetActions(uid)
                    .Select(a => entities.GetComponent<MetaDataComponent>(a.Owner).EntityPrototype?.ID).ToHashSet();
                var missing = agent.Actions.OfType<MCAIActionUse>()
                    .Select(a => a.ActionPrototype.Id).Where(id => !buttons.Contains(id)).Distinct();
                Assert.That(missing, Is.Empty, proto.ID);
                count++;
                entities.DeleteEntity(uid);
            }

            Assert.That(count, Is.GreaterThanOrEqualTo(40));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("MCXenoShrike")]
    [TestCase("MCXenoQueen")]
    public async Task RoyalEvolutionStartsWithoutPoints(string caste)
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;

        await server.WaitAssertion(() =>
        {
            var hive = entities.SpawnEntity("MCXenoHive", map.GridCoords);
            var drone = entities.SpawnEntity("MCXenoDrone", map.GridCoords);
            server.System<MCSharedXenoHiveSystem>().SetHive(drone, hive);

            var component = entities.GetComponent<XenoEvolutionComponent>(drone);
            var evolution = server.System<XenoEvolutionSystem>();
            evolution.SetPoints((drone, component), 0);

            Assert.That(component.Max > component.Points, Is.True);
            Assert.That(evolution.TryStartEvolution((drone, component), caste, autonomous: false), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RejectedEvolutionAndDeletedSurveyGridDoNotLeakState()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        EntityUid larva = default;
        await server.WaitAssertion(() =>
        {
            var hive = entities.SpawnEntity("MCXenoHive", map.GridCoords);
            larva = entities.SpawnEntity("MCXenoRafikAI", map.GridCoords);
            server.System<MCSharedXenoHiveSystem>().SetHive(larva, hive);
            var agent = entities.GetComponent<MCAIAgentComponent>(larva);
            var after = server.System<SharedDoAfterSystem>();
            var pending = new XenoEvolutionDoAfterEvent("MCXenoDrone");
            var args = new DoAfterArgs(entities, larva, TimeSpan.FromSeconds(5), pending, larva);
            Assert.That(after.TryStartDoAfter(args, out var id), Is.True);
            after.Cancel(id.Value);
            agent.Memory.ContainerSet<EntProtoId>("SuggestedCaste", "MCXenoWarrior");
            agent.Memory.ContainerSet<EntProtoId>("SuggestedVariant", "MCXenoWarriorAI");
            var action = agent.Actions.OfType<MCAIActionEvolve>().Single();
            action.RaiseUpdate(entities, (larva, agent), 0.05f);
            Assert.That(after.GetRunningDoAfter(larva), Is.Null);
        });
        await pair.RunTicksSync(3);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.HasComponent<MCAIEvolutionComponent>(larva), Is.False);
            var hunter = entities.SpawnEntity("MCXenoWarriorAI", map.GridCoords);
            var planner = server.System<MCHivePlanningSystem>();
            planner.Survey(hunter);
            entities.DeleteEntity(map.Grid);
            planner.StartPlanningJobs();
            planner.StartPlanningJobs();
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PerceptionIgnoresFoldedAndEmptySentries()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var perception = server.System<MCAIXenoPerceptionSystem>();
            var folded = entities.SpawnEntity("MCSentrySniper", map.GridCoords);
            var deployed = entities.SpawnEntity("MCSentrySniperDeployed", map.GridCoords);
            Assert.That(perception.IsActiveContact(folded), Is.False);
            Assert.That(perception.IsActiveContact(deployed), Is.True);
            var rounds = entities.GetComponent<MCSentryRoundsComponent>(deployed);
            rounds.Rounds = 0;
            entities.Dirty(deployed, rounds);
            Assert.That(perception.IsActiveContact(deployed), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task FightersSeeAndApproachAcrossLandedShuttleBoundary(bool boarding)
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var ship = map.Grid.Owner;
        EntityUid land = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            land = maps.CreateMap(out _, runMapInit: true);
            var floor = entities.EnsureComponent<MapGridComponent>(land);
            for (var x = -9; x <= 9; x++)
            {
                for (var y = -3; y <= 3; y++)
                {
                    maps.SetTile(land, floor, new Vector2i(x, y), map.Tile.Tile);
                    if (x >= 0 && x <= 6)
                    {
                        maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                    }
                }
            }

            var shuttle = entities.EnsureComponent<ShuttleComponent>(ship);
            var system = server.System<ShuttleSystem>();
            var destination = new EntityCoordinates(land, 0f, 0f);
            system.FTLToCoordinates(ship, shuttle, destination, Angle.Zero, 0.2f, system.DefaultArrivalTime + 0.5f);
        });

        var landed = false;
        for (var i = 0; i < 80 && !landed; i++)
        {
            await pair.RunTicksSync(10);
            await server.WaitPost(() => landed = entities.GetComponent<TransformComponent>(ship).MapUid == land);
        }

        Assert.That(landed, Is.True);
        EntityUid warrior = default;
        EntityUid enemy = default;
        await server.WaitPost(() =>
        {
            var inside = new EntityCoordinates(ship, 3.5f, 0.5f);
            var outside = new EntityCoordinates(land, -2.5f, 0.5f);
            enemy = entities.SpawnEntity("MCMobHuman", boarding ? inside : outside);
            warrior = entities.SpawnEntity("MCXenoWarriorAI", boarding ? outside : inside);
        });

        await pair.RunTicksSync(6);
        await server.WaitAssertion(() =>
        {
            var agent = entities.GetComponent<MCAIAgentComponent>(warrior);
            Assert.That(agent.Memory.ContainerTryGet<EntityUid>("hostile", out var seen), Is.True);
            Assert.That(seen, Is.EqualTo(enemy));
        });
        await pair.RunTicksSync(140);
        await server.WaitAssertion(() =>
            Assert.That(entities.GetComponent<DamageableComponent>(enemy).TotalDamage.Float(), Is.Positive));
        await server.WaitPost(() => entities.DeleteEntity(land));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BurningXenoClearsFlamesBeforeRolling()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        EntityUid xeno = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = 0; x <= 8; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            xeno = entities.SpawnEntity("MCXenoDefenderAI", origin);
            for (var x = 0; x <= 2; x++)
            {
                entities.SpawnEntity("MCFireFlamethrower", new EntityCoordinates(map.Grid, x + 0.5f, 0.5f));
            }

            server.System<SharedRMCFlammableSystem>().Ignite(xeno, 1, 30, 30, igniteDamage: false);
        });

        var resisted = false;
        for (var i = 0; i < 120 && !resisted; i++)
        {
            await pair.RunTicksSync(1);
            await server.WaitAssertion(() =>
            {
                resisted = entities.GetComponent<FlammableComponent>(xeno).Resisting;
                if (!resisted)
                    return;

                var position = entities.GetComponent<TransformComponent>(xeno).LocalPosition;
                Assert.That(position.X, Is.GreaterThanOrEqualTo(4f));
                Assert.That(entities.HasComponent<SteppingOnFireComponent>(xeno), Is.False);
            });
        }

        Assert.That(resisted, Is.True, "The xeno should extinguish itself once it is clear of the flames.");
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task XenoConsumesNearbyFloorJellyBeforeIgnition()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        EntityUid xeno = default;
        EntityUid jelly = default;
        EntityUid foreign = default;
        await server.WaitPost(() =>
        {
            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            server.System<SharedMapSystem>().SetTile(map.Grid, new Vector2i(1, 0), map.Tile.Tile);
            var hives = server.System<MCSharedXenoHiveSystem>();
            var hive = entities.SpawnEntity("MCXenoHive", origin);
            xeno = entities.SpawnEntity("MCXenoWarriorAI", origin);
            hives.SetHive(xeno, hive);
            foreign = entities.SpawnEntity("MCXenoResinJelly", origin);
            hives.SetHive(foreign, entities.SpawnEntity("MCXenoHive", origin));
            jelly = entities.SpawnEntity("MCXenoResinJelly", new EntityCoordinates(map.Grid, 1.5f, 0.5f));
            hives.SetHive(jelly, hive);
        });

        await pair.RunTicksSync(100);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.HasComponent<MCXenoResinJellyFireproofComponent>(xeno), Is.True);
            Assert.That(entities.EntityExists(jelly), Is.False);
            Assert.That(entities.EntityExists(foreign), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("MCXenoBullAI", false)]
    [TestCase("MCXenoDefilerAI", false)]
    [TestCase("MCXenoGorgerAI", false)]
    [TestCase("MCXenoGorgerPrimordialAI", false)]
    [TestCase("MCXenoForgerAI", false)]
    [TestCase("MCXenoWarlockAI", false)]
    [TestCase("MCXenoBullAI", true)]
    public async Task AssaultXenoRespondsToMarineGroupBasedOnHealth(string prototype, bool wounded)
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var marines = new List<EntityUid>();
        EntityUid xeno = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -10; x <= 8; x++)
            {
                for (var y = -1; y <= 1; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            xeno = entities.SpawnEntity(prototype, origin);
            var hive = entities.SpawnEntity("MCXenoHive", origin);
            server.System<MCSharedXenoHiveSystem>().SetHive(xeno, hive);
            if (wounded)
            {
                var hit = server.System<MCXenoHealSystem>().GetHealthAlive(xeno) * 0.35f;
                var damage = new DamageSpecifier { DamageDict = { ["MCBrute"] = hit } };
                server.System<DamageableSystem>().TryChangeDamage(xeno, damage, ignoreResistances: true);
            }

            for (var y = -1; y <= 1; y++)
            {
                marines.Add(entities.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, 5.5f, y + 0.5f)));
            }
        });

        await pair.RunTicksSync(15);
        await server.WaitAssertion(() =>
        {
            var memory = entities.GetComponent<MCAIAgentComponent>(xeno).Memory;
            Assert.That(memory.StateHas("Enemy"), Is.True);
            Assert.That(memory.StateHas("Retreat"), Is.EqualTo(wounded));
        });

        await pair.RunTicksSync(wounded ? 30 : 200);
        await server.WaitAssertion(() =>
        {
            if (wounded)
            {
                Assert.That(entities.GetComponent<TransformComponent>(xeno).LocalPosition.X, Is.Negative);
                return;
            }

            Assert.That(marines.Any(uid => entities.GetComponent<DamageableComponent>(uid).TotalDamage > 0), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HiveFireProtectionAndAllyRescue()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        EntityUid ally = default;
        EntityUid drone = default;
        EntityUid other = default;
        EntityUid flame = default;
        await server.WaitAssertion(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -2; x <= 8; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            var hives = server.System<MCSharedXenoHiveSystem>();
            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var hive = entities.SpawnEntity("MCXenoHive", origin);
            drone = entities.SpawnEntity("MCXenoDroneAI", origin);
            ally = entities.SpawnEntity("MCXenoDrone", new EntityCoordinates(map.Grid, 1.5f, 0.5f));
            var jelly = entities.SpawnEntity("MCXenoResinJelly", origin);
            flame = entities.SpawnEntity("MCTileFireXenoAcid", new EntityCoordinates(map.Grid, 6.5f, 0.5f));
            foreach (var uid in new[] { drone, ally, jelly, flame })
            {
                hives.SetHive(uid, hive);
            }

            other = entities.SpawnEntity("MCXenoDrone", new EntityCoordinates(map.Grid, 8.5f, 0.5f));
            var rival = entities.SpawnEntity("MCXenoHive", new EntityCoordinates(map.Grid, 8.5f, 0.5f));
            hives.SetHive(other, rival);
        });
        await pair.RunTicksSync(1);
        await server.WaitAssertion(() =>
        {
            var fire = server.System<MCAIFireHazardSystem>();
            Assert.That(entities.GetComponent<TransformComponent>(flame).Anchored, Is.True, "Fire must be anchored");
            Assert.That(fire.IsProtected(other), Is.False, "Rival must be vulnerable");
            Assert.That(server.System<MCSharedXenoHiveSystem>().FromSameHive(other, flame), Is.False);
            var tile = new Vector2i(6, 0);
            Assert.That(fire.IsNearFire(drone, map.Grid, tile, 0), Is.False);
            Assert.That(fire.IsNearFire(other, map.Grid, tile, 0), Is.True, "Foreign fire must be avoided");
            entities.EnsureComponent<MCXenoResinJellyFireproofComponent>(other);
            Assert.That(fire.IsNearFire(other, map.Grid, tile, 0), Is.False);
            entities.RemoveComponent<MCXenoResinJellyFireproofComponent>(other);
            Assert.That(fire.IsNearFire(other, map.Grid, tile, 0), Is.True);
            server.System<SharedRMCFlammableSystem>().Ignite(ally, 1, 30, 30, igniteDamage: false);
        });

        await pair.RunTicksSync(90);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.HasComponent<MCXenoResinJellyFireproofComponent>(ally), Is.True);
            Assert.That(server.System<SharedRMCFlammableSystem>().IsOnFire(ally), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task FollowOrderAndLostRecoverySiteOverrideStaleObjectives()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        EntityCoordinates At(int x, int y) => new(map.Grid, x + 0.5f, y + 0.5f);

        EntityUid spider = default;
        EntityUid barrier = default;
        EntityUid guard = default;
        EntityUid hive = default;
        await server.WaitPost(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -10; x <= 15; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
                maps.SetTile(map.Grid, new Vector2i(x, 32), map.Tile.Tile);
            }

            var widow = entities.SpawnEntity("MCXenoWidow", At(-9, 0));
            spider = entities.SpawnEntity("MCXenoSummonSpiderling", At(0, 0));
            entities.EnsureComponent<MCXenoSummonedComponent>(spider).OwnerUid = widow;
            server.System<MCXenoOrderSystem>().SetOrder(widow, spider, "follow");
            barrier = entities.SpawnEntity("MCBarricadeMetal", At(3, 0));

            var hives = server.System<MCSharedXenoHiveSystem>();
            hive = entities.SpawnEntity("MCXenoHive", At(0, 32));
            guard = entities.SpawnEntity("MCXenoDefenderAI", At(0, 32));
            hives.SetHive(entities.SpawnEntity("MCXenoWeedsNode", At(1, 32)), hive);
            hives.SetHive(guard, hive);
            server.System<MCXenoPlasmaSystem>().RemovePlasma(guard, 200);
        });

        await pair.RunTicksSync(30);
        await server.WaitAssertion(() =>
        {
            var memory = entities.GetComponent<MCAIAgentComponent>(guard).Memory;
            Assert.That(memory.StateHas("RecoverySiteFound"), Is.True);
            foreach (var (_, transform) in entities.EntityQuery<XenoWeedsComponent, TransformComponent>(true).ToArray())
            {
                if (transform.GridUid == map.Grid && transform.Coordinates.Y > 30)
                {
                    entities.DeleteEntity(transform.Owner);
                }
            }

            var next = entities.SpawnEntity("MCXenoWeedsNode", At(12, 32));
            server.System<MCSharedXenoHiveSystem>().SetHive(next, hive);
        });

        await pair.RunTicksSync(100);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<TransformComponent>(spider).Coordinates.X, Is.LessThan(-4f));
            Assert.That(entities.GetComponent<DamageableComponent>(barrier).TotalDamage.Float(), Is.Zero);
            Assert.That(entities.GetComponent<TransformComponent>(guard).Coordinates.X, Is.GreaterThan(3f));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DisabledPathfindingDoesNotRetryThroughFire()
    {
        await using var pair = await PoolManager.GetServerClient(Settings);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        EntityUid xeno = default;
        await server.WaitPost(() =>
        {
            server.CfgMan.SetCVar(CCVars.NPCPathfinding, false);
            for (var x = 0; x <= 8; x++)
            {
                server.System<SharedMapSystem>().SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            xeno = entities.SpawnEntity("MCXenoDefender", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            entities.SpawnEntity("RMCTileFire", new EntityCoordinates(map.Grid, 4.5f, 0.5f));
            entities.EnsureComponent<ActiveNPCComponent>(xeno);
            entities.EnsureComponent<InputMoverComponent>(xeno);
            var steering = server.System<NPCSteeringSystem>();
            var route = steering.Register(xeno, new EntityCoordinates(map.Grid, 8.5f, 0.5f));
            steering.ConfigureFloorRoute(route, 0.5f, PathFlags.AvoidFire);
        });

        for (var i = 0; i < 20; i++)
        {
            await pair.RunTicksSync(1);
            await server.WaitAssertion(() =>
            {
                var steering = entities.GetComponent<NPCSteeringComponent>(xeno);
                Assert.That(steering.PathfindToken, Is.Null);
                Assert.That(steering.FailedPathCount, Is.Zero);
            });
        }

        await server.WaitAssertion(() =>
            Assert.That(entities.GetComponent<NPCSteeringComponent>(xeno).Status, Is.EqualTo(SteeringStatus.NoPath)));
        await pair.CleanReturnAsync();
    }
}
