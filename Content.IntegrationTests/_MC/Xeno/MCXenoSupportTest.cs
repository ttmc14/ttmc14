using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Pair;
using Content.Shared._MC.Damage;
using Content.Shared._MC.Xeno.Abilities.Drone.AcidicSalve;
using Content.Shared._MC.Xeno.Abilities.Drone.EssenceLink;
using Content.Shared._MC.Xeno.Abilities.Drone.Recycle;
using Content.Shared._MC.Xeno.Heal;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._MC.Xeno.Sunder;
using Content.Shared._RMC14.Actions;
using Content.Shared._RMC14.Atmos;
using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests._MC.Xeno;

[TestFixture]
public sealed class MCXenoSupportTest
{
    private static readonly bool[] ChangedEndpoints = [true, false];
    private static readonly SalveTarget[] SalveCases =
        [SalveTarget.Valid, SalveTarget.Burning, SalveTarget.OtherHive, SalveTarget.OutOfRange];

    public enum SalveTarget
    {
        Valid,
        Burning,
        OtherHive,
        OutOfRange,
    }

    private static (EntityUid Drone, EntityUid Sister, EntityUid Hive) SpawnPartners(
        TestPair pair,
        EntityCoordinates origin)
    {
        var server = pair.Server;
        var hives = server.System<MCSharedXenoHiveSystem>();
        var hive = server.EntMan.SpawnAttachedTo("MCXenoHive", origin);
        var drone = server.EntMan.SpawnAttachedTo("MCXenoDrone", origin);
        var sister = server.EntMan.SpawnAttachedTo("MCXenoGorger", origin.Offset(Vector2.UnitX));
        hives.SetHive(drone, hive);
        hives.SetHive(sister, hive);
        return (drone, sister, hive);
    }

    private static void StartLink(TestPair pair, EntityUid drone, EntityUid sister)
    {
        var server = pair.Server;
        var actions = server.System<SharedActionsSystem>();
        var link = server.System<SharedRMCActionsSystem>()
            .GetActionsWithEvent<MCXenoEssenceLinkActionEvent>(drone).Single();
        actions.SetEventTarget(link, sister);
        actions.PerformAction(drone, link);
    }

    /// <summary>
    /// Checks that changing either partner's hive breaks the link even if the change is immediately reversed.
    /// </summary>
    [TestCaseSource(nameof(ChangedEndpoints))]
    public async Task HiveChangeBreaksLinkBeforeNextPulse(bool changeDrone)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            Connected = true,
            NoLoadTestPrototypes = true,
        });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var hives = server.System<MCSharedXenoHiveSystem>();
        var links = server.System<MCXenoEssenceLinkSystem>();
        EntityUid drone = default;
        EntityUid sister = default;
        EntityUid hive = default;

        await server.WaitAssertion(() =>
        {
            (drone, sister, hive) = SpawnPartners(pair, map.GridCoords);
            StartLink(pair, drone, sister);
        });

        await pair.RunTicksSync(100);
        await server.WaitAssertion(() =>
        {
            Assert.That(links.IsLinked(drone, sister), Is.True);
            var otherHive = server.EntMan.SpawnAttachedTo("MCXenoHive", map.GridCoords);
            var member = changeDrone ? drone : sister;
            hives.SetHive(member, otherHive);
            hives.SetHive(member, hive);
            Assert.That(links.IsLinked(drone, sister), Is.False);
            var link = server.EntMan.GetComponent<MCXenoEssenceLinkComponent>(drone);
            Assert.That(link.Target, Is.Null);
            Assert.That(link.Level, Is.Zero);
        });
        await pair.RunTicksSync(2);
        await server.WaitAssertion(() =>
            Assert.That(server.EntMan.HasComponent<MCXenoEssenceLinkTargetComponent>(sister), Is.False));
        await server.WaitPost(() => server.System<SharedMapSystem>().DeleteMap(map.MapId));
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Checks that salve completes on a living xeno within reach and heals burns before brute damage.
    /// </summary>
    [TestCaseSource(nameof(SalveCases))]
    public async Task SalveRechecksTargetAfterChannel(SalveTarget scenario)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            Connected = true,
            NoLoadTestPrototypes = true,
        });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var hives = server.System<MCSharedXenoHiveSystem>();
        var actions = server.System<SharedActionsSystem>();
        var health = server.System<MCXenoHealSystem>();
        var damage = server.System<MCDamageableSystem>();
        var plasma = server.System<MCXenoPlasmaSystem>();
        var sunder = server.System<MCXenoSunderSystem>();
        var fire = server.System<SharedRMCFlammableSystem>();
        EntityUid drone = default;
        EntityUid sister = default;
        var before = 0f;
        var remaining = 0f;

        await server.WaitAssertion(() =>
        {
            (drone, sister, _) = SpawnPartners(pair, map.GridCoords);
            damage.AdjustBruteLoss(sister, 60);
            damage.AdjustBurnLoss(sister, 10);
            sunder.SetSunder(sister, 50);
            before = health.GetHealth(sister);
            remaining = plasma.GetPlasma(drone);
            var salve = server.System<SharedRMCActionsSystem>()
                .GetActionsWithEvent<MCXenoAcidicSlaveActionEvent>(drone).Single();
            actions.SetEventTarget(salve, sister);
            actions.PerformAction(drone, salve);
        });

        // Change the target during the channel, after its initial state has reached the client.
        await pair.RunTicksSync(10);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.System<SharedDoAfterSystem>().GetRunningDoAfter(drone), Is.Not.Null);
            if (scenario == SalveTarget.OtherHive)
            {
                hives.SetHive(sister, server.EntMan.SpawnAttachedTo("MCXenoHive", map.GridCoords));
            }

            if (scenario == SalveTarget.Burning)
            {
                Assert.That(fire.Ignite(sister, 1, 10, 10, igniteDamage: false), Is.True);
                Assert.That(fire.IsOnFire(sister), Is.True);
            }

            if (scenario == SalveTarget.OutOfRange)
            {
                server.System<SharedTransformSystem>().SetCoordinates(sister, map.GridCoords.Offset(Vector2.UnitX * 3));
            }
        });

        await pair.RunTicksSync(30);
        await server.WaitAssertion(() =>
        {
            if (scenario != SalveTarget.OutOfRange)
            {
                Assert.That(health.GetHealth(sister), Is.GreaterThan(before));
                Assert.That(plasma.GetPlasma(drone), Is.LessThan(remaining));
                if (scenario == SalveTarget.Valid)
                {
                    Assert.That(damage.GetBurnLoss(sister), Is.Zero);
                    Assert.That(damage.GetBruteLoss(sister), Is.GreaterThan(0));
                    Assert.That(sunder.GetSunder(sister), Is.EqualTo(0.5f).Within(0.0001f));
                }

                return;
            }

            Assert.That(health.GetHealth(sister), Is.LessThanOrEqualTo(before));
            Assert.That(plasma.GetPlasma(drone), Is.GreaterThanOrEqualTo(remaining));
        });
        await server.WaitPost(() => server.System<SharedMapSystem>().DeleteMap(map.MapId));
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Checks the windup, healing, resource cost, range and manual cancellation of a drone link.
    /// </summary>
    [Test]
    public async Task DroneSharesHealingAndPaysForNearbyRegeneration()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            Connected = true,
            NoLoadTestPrototypes = true,
        });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var actions = server.System<SharedActionsSystem>();
        var health = server.System<MCXenoHealSystem>();
        var damage = server.System<MCDamageableSystem>();
        var plasma = server.System<MCXenoPlasmaSystem>();
        var sunder = server.System<MCXenoSunderSystem>();
        var links = server.System<MCXenoEssenceLinkSystem>();
        var transform = server.System<SharedTransformSystem>();
        EntityUid drone = default;
        EntityUid sister = default;

        await server.WaitAssertion(() =>
        {
            (drone, sister, _) = SpawnPartners(pair, map.GridCoords);
            StartLink(pair, drone, sister);
        });

        await pair.RunTicksSync(100);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.HasComponent<MCXenoEssenceLinkTargetComponent>(sister), Is.True);
            var before = health.GetHealth(drone);
            damage.AdjustBruteLoss(sister, 60);
            Assert.That(health.GetHealth(drone), Is.EqualTo(before));
            damage.AdjustBruteLoss(drone, 50);
            sunder.SetSunder(drone, 50);
            health.Heal(drone, -10);
            Assert.That(health.GetHealth(drone), Is.EqualTo(before - 50).Within(0.02));
            health.Heal(sister, 20);
            Assert.That(health.GetHealth(drone), Is.EqualTo(before - 48).Within(0.02));
            Assert.That(sunder.GetSunder(drone), Is.EqualTo(0.502f).Within(0.0001f));
        });

        var remaining = 0f;
        var healthOutOfRange = 0f;
        await server.WaitAssertion(() =>
        {
            remaining = plasma.GetPlasma(drone);
            transform.SetCoordinates(sister, map.GridCoords.Offset(new Vector2(6, 6)));
            Assert.That(links.IsWithinTileRange(drone, sister, 6), Is.True);
        });
        await pair.RunTicksSync(60);
        await server.WaitAssertion(() =>
        {
            Assert.That(plasma.GetPlasma(drone), Is.LessThan(remaining));
            Assert.That(health.GetHealth(sister), Is.GreaterThan(health.GetHealthAlive(sister) - 40));
            remaining = plasma.GetPlasma(drone);
            healthOutOfRange = health.GetHealth(sister);
            transform.SetCoordinates(sister, map.GridCoords.Offset(new Vector2(7, 6)));
            Assert.That(links.IsWithinTileRange(drone, sister, 6), Is.False);
        });

        await pair.RunTicksSync(60);
        await server.WaitAssertion(() =>
        {
            // The drone still regenerates its own plasma while the link is dormant.
            Assert.That(plasma.GetPlasma(drone), Is.GreaterThanOrEqualTo(remaining));
            Assert.That(health.GetHealth(sister), Is.EqualTo(healthOutOfRange));
            var link = server.System<SharedRMCActionsSystem>()
                .GetActionsWithEvent<MCXenoEssenceLinkActionEvent>(drone).Single();
            actions.SetEventTarget(link, drone);
            actions.PerformAction(drone, link);
        });
        await pair.RunTicksSync(2);
        await server.WaitAssertion(() =>
            Assert.That(server.EntMan.HasComponent<MCXenoEssenceLinkTargetComponent>(sister), Is.False));
        await server.WaitPost(() => server.System<SharedMapSystem>().DeleteMap(map.MapId));
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Checks the royal castes' granted actions against dead and revived hive members.
    /// </summary>
    [Test]
    public async Task RoyalCastesRecycleOnlyDeadXenos()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            Connected = true,
            NoLoadTestPrototypes = true,
        });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var actions = server.System<SharedActionsSystem>();
        var states = server.System<MobStateSystem>();
        var xenoActions = server.System<SharedRMCActionsSystem>();
        EntityUid corpse = default;
        EntityUid revived = default;

        await server.WaitAssertion(() =>
        {
            var queen = server.EntMan.SpawnAttachedTo("MCXenoQueen", map.GridCoords);
            var shrike = server.EntMan.SpawnAttachedTo("MCXenoShrike", map.GridCoords.Offset(Vector2.UnitY * 4));
            corpse = StartRecycling(queen, Vector2.UnitX);
            revived = StartRecycling(shrike, Vector2.UnitY * 4 + Vector2.UnitX);
        });

        await pair.RunTicksSync(10);
        await server.WaitPost(() => states.ChangeMobState(revived, MobState.Alive));
        await pair.RunTicksSync(180);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.EntityExists(corpse), Is.False);
            Assert.That(server.EntMan.EntityExists(revived), Is.True);
        });
        await server.WaitPost(() => server.System<SharedMapSystem>().DeleteMap(map.MapId));
        await pair.CleanReturnAsync();

        EntityUid StartRecycling(EntityUid caster, Vector2 offset)
        {
            Assert.That(server.EntMan.HasComponent<MCXenoRecycleComponent>(caster), Is.True);
            var target = server.EntMan.SpawnAttachedTo("MCXenoDrone", map.GridCoords.Offset(offset));
            states.ChangeMobState(target, MobState.Dead);
            var recycle = xenoActions.GetActionsWithEvent<MCXenoRecycleActionEvent>(caster).Single();
            actions.SetEventTarget(recycle, target);
            actions.PerformAction(caster, recycle);
            return target;
        }
    }
}
