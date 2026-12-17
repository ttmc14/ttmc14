using System;
using Content.Shared._MC.Rules.Common;
using Content.Shared._MC.Xeno.Heal;
using Content.Shared._MC.Xeno.Hive.Components;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._RMC14.Xenonids.Pheromones;
using Content.Shared.Damage;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests;

[TestFixture]
public sealed class MCXenoBalanceTest
{
    private const string RecoveryPrototype = """
        - type: entity
          id: MCXenoRecoveryTestDrone
          parent: MCXenoDrone
          components:
          - type: XenoRecoveryPheromones
            multiplier: 1
        """;

    [Test]
    public async Task TierLimitsUseMarinePopulationAndHiveReserveInEveryMode()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { NoLoadTestPrototypes = true });
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var server = pair.Server;
        var entities = server.EntMan;
        var prototypes = server.ResolveDependency<IPrototypeManager>();

        await server.WaitAssertion(() =>
        {
            var hives = server.System<MCSharedXenoHiveSystem>();
            (string Mode, int SecondTierTwoAt, int SecondTierThreeAt, int TierTwoAtTwenty)[] modes =
                [("MCCrash", 3, 9, 8), ("MCWarfare", 3, 9, 8), ("MCDistressSignal", 4, 10, 7)];

            foreach (var (mode, secondTierTwoAt, secondTierThreeAt, tierTwoAtTwenty) in modes)
            {
                var rule = prototypes.Index<EntityPrototype>(mode);
                Assert.That(rule.TryGetComponent<MCRuleXenoSetupHiveComponent>(out var setup, entities.ComponentFactory),
                    Is.True, mode);
                var uid = entities.SpawnEntity("MCXenoHive", map.GridCoords);
                var hive = new Entity<MCXenoHiveComponent>(uid, entities.GetComponent<MCXenoHiveComponent>(uid));
                hives.SetConfiguration(uid, setup!.Configuration);

                AssertLimits(1, 1, 1);
                AssertLimits(secondTierTwoAt - 1, 1, 1);
                AssertLimits(secondTierTwoAt, 2, 1);
                Assert.That(hives.GetTierSlots(hive, secondTierThreeAt - 1, 2, 3)[3], Is.EqualTo(1), mode);
                Assert.That(hives.GetTierSlots(hive, secondTierThreeAt, 2, 3)[3], Is.EqualTo(2), mode);
                AssertLimits(20, tierTwoAtTwenty, 3);

                hives.SetBurrowedLarva(uid, 2);
                AssertLimits(1, 3, 1);
                hives.SetHive(entities.SpawnEntity("MCXenoShrike", map.GridCoords), uid);
                AssertLimits(1, 4, 2);

                var tower = entities.SpawnEntity("MCXenoStructureTowerPsychic", map.GridCoords);
                hives.SetHive(tower, uid);
                AssertLimits(1, 6, 3);
                entities.DeleteEntity(tower);

                for (var i = 0; i < 3; i++)
                {
                    hives.SetHive(entities.SpawnEntity("MCXenoPraetorian", map.GridCoords), uid);
                }

                AssertLimits(1, 1, 3);
                hives.SetBurrowedLarva(uid, 0);
                AssertLimits(1, 0, 3);

                hives.SetHive(entities.SpawnEntity("MCXenoSpitter", map.GridCoords), uid);
                hives.SetHive(entities.SpawnEntity("MCXenoSpitter", map.GridCoords), uid);
                AssertLimits(1, 2, 3);

                var available = hives.GetAvailableTierSlots(hive);
                Assert.That(available[2], Is.Zero, mode);
                Assert.That(available[3], Is.Zero, mode);

                void AssertLimits(int marines, int tierTwo, int tierThree)
                {
                    var slots = hives.GetTierSlots(hive, marines, 2, 3);
                    Assert.That(slots[2], Is.EqualTo(tierTwo), $"{mode}, {marines} marines, T2");
                    Assert.That(slots[3], Is.EqualTo(tierThree), $"{mode}, {marines} marines, T3");
                }
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RecoveryPheromonesSpeedUpTheRampAndBypassTheDamageDelay()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { NoLoadTestPrototypes = true });
        await pair.LoadPrototypes([RecoveryPrototype]);
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var server = pair.Server;
        var entities = server.EntMan;

        await server.WaitAssertion(() =>
        {
            var hives = server.System<MCSharedXenoHiveSystem>();
            var heal = server.System<MCXenoHealSystem>();
            var damage = server.System<DamageableSystem>();
            var hive = entities.SpawnEntity("MCXenoHive", map.GridCoords);
            var plain = entities.SpawnEntity("MCXenoDrone", map.GridCoords);
            var covered = entities.SpawnEntity("MCXenoRecoveryTestDrone", map.GridCoords);
            hives.SetHive(plain, hive);
            hives.SetHive(covered, hive);

            var plainRegen = entities.GetComponent<MCXenoHealComponent>(plain);
            var coveredRegen = entities.GetComponent<MCXenoHealComponent>(covered);
            var nextCoveredTick = coveredRegen.RegenerationTimeNext;
            var hit = new DamageSpecifier { DamageDict = { ["MCBrute"] = 50 } };
            damage.TryChangeDamage(plain, hit, ignoreResistances: true);
            damage.TryChangeDamage(covered, hit, ignoreResistances: true);

            Assert.That(plainRegen.RegenerationTimeNext,
                Is.EqualTo(server.Timing.CurTime + plainRegen.RegenerationDelay));
            Assert.That(coveredRegen.RegenerationTimeNext, Is.EqualTo(nextCoveredTick));
            Assert.That(nextCoveredTick - server.Timing.CurTime, Is.LessThanOrEqualTo(TimeSpan.FromSeconds(1)));

            heal.HealWounds(plain, powerScaling: true);
            heal.HealWounds(covered, powerScaling: true);
            Assert.That(plainRegen.RegenerationPower, Is.EqualTo(0.10f).Within(0.0001f));
            Assert.That(coveredRegen.RegenerationPower, Is.EqualTo(0.15f).Within(0.0001f));

            heal.HealWounds(plain, powerScaling: true);
            heal.HealWounds(covered, powerScaling: true);
            Assert.That(plainRegen.RegenerationPower, Is.EqualTo(0.20f).Within(0.0001f));
            Assert.That(coveredRegen.RegenerationPower, Is.EqualTo(0.30f).Within(0.0001f));

            entities.RemoveComponent<XenoRecoveryPheromonesComponent>(covered);
            damage.TryChangeDamage(covered, hit, ignoreResistances: true);
            Assert.That(coveredRegen.RegenerationPower, Is.Zero);
            Assert.That(coveredRegen.RegenerationTimeNext,
                Is.EqualTo(server.Timing.CurTime + coveredRegen.RegenerationDelay));
        });

        await pair.CleanReturnAsync();
    }
}
