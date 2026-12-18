using System.Linq;
using Content.Server.Light.EntitySystems;
using Content.Shared._MC.Xeno.Abilities.King;
using Content.Shared._MC.Xeno.Abilities.Royal;
using Content.Shared._MC.Xeno.Construction.Eggs;
using Content.Shared._MC.Xeno.Evolution.Primordial;
using Content.Shared._MC.Xeno.Hive.Join;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Damage;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Light.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests._MC.Xeno;

[TestFixture]
public sealed class MCXenoRoyalTest
{
    [Test]
    public async Task RoyalActionsAndPrimordialUnlockAreCasteSpecific()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { NoLoadTestPrototypes = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var actions = server.System<SharedActionsSystem>();
        var hives = server.System<MCSharedXenoHiveSystem>();
        var mobs = server.System<MobThresholdSystem>();
        var plasma = server.System<MCXenoPlasmaSystem>();
        var primordial = server.System<MCXenoPrimordialSystem>();
        var position = new EntityCoordinates(map.Grid, 0.5f, 0.5f);

        await server.WaitAssertion(() =>
        {
            var hive = entities.SpawnAtPosition("MCXenoHive", position);
            var foreignHive = entities.SpawnAtPosition("MCXenoHive", position);
            var king = entities.SpawnAtPosition("MCXenoKing", position);
            var queen = entities.SpawnAtPosition("MCXenoQueen", position);
            var conqueror = entities.SpawnAtPosition("MCXenoKingConqueror", position);
            var foreignKing = entities.SpawnAtPosition("MCXenoKing", position);
            hives.SetHive(king, hive);
            hives.SetHive(queen, hive);
            hives.SetHive(conqueror, hive);
            hives.SetHive(foreignKing, foreignHive);

            Assert.That(mobs.GetThresholdForState(king, MobState.Critical).Float(), Is.EqualTo(700f));
            Assert.That(mobs.GetThresholdForState(queen, MobState.Critical).Float(), Is.EqualTo(600f));
            Assert.That(Find(king, "MCActionXenoKingRoar"), Is.Not.Null);
            Assert.That(Find(queen, "MCActionXenoQueenLayEgg"), Is.Not.Null);
            Assert.That(Find(king, "MCActionXenoKingZeroForm"), Is.Null);
            Assert.That(Find(conqueror, "MCActionXenoKingRoar"), Is.Null);
            Assert.That(entities.HasComponent<MCXenoKingComponent>(conqueror), Is.False);
            Assert.That(entities.HasComponent<MCXenoRoyalCommandComponent>(conqueror), Is.False);
            Assert.That(entities.HasComponent<MCXenoRoyalEggLayerComponent>(queen), Is.True);
            Assert.That(entities.HasComponent<MCXenoEggComponent>(entities.SpawnAtPosition("MCXenoRoyalEgg", position)), Is.True);

            plasma.RemovePlasma(king, 700);
            plasma.RemovePlasma(foreignKing, 700);
            actions.PerformAction(queen, Find(queen, "MCActionXenoQueenPlasmaScreech")!.Value, predicted: false);
            Assert.That(plasma.GetPlasma(king), Is.EqualTo(900f));
            Assert.That(plasma.GetPlasma(foreignKing), Is.EqualTo(500f));
            Assert.That(plasma.GetPlasma(queen), Is.EqualTo(900f));

            Assert.That(primordial.TryUnlock(hive, 4), Is.True);
            Assert.That(Find(queen, "MCActionXenoToggleChargingQueen"), Is.Not.Null);
            Assert.That(Find(king, "MCActionXenoKingZeroForm"), Is.Not.Null);
            Assert.That(Find(conqueror, "MCActionXenoKingZeroForm"), Is.Null);
            Assert.That(Find(conqueror, "MCActionXenoConquerorObliteration"), Is.Not.Null);

            var summon = Find(king, "MCActionXenoKingSummon")!.Value;
            var kings = server.System<MCXenoKingSystem>();
            actions.PerformAction(king, summon, predicted: false);
            Assert.That(kings.TryCancelPsychicSummon(king), Is.True);
            Assert.That(kings.TryCancelPsychicSummon(king), Is.False);
            Assert.That(summon.Comp.Cooldown?.End, Is.EqualTo(server.Timing.CurTime + TimeSpan.FromSeconds(5)));
            Assert.That(plasma.GetPlasma(king), Is.EqualTo(900f));
        });

        await pair.CleanReturnAsync();

        Entity<ActionComponent>? Find(EntityUid owner, string id)
        {
            foreach (var action in actions.GetActions(owner))
            {
                if (entities.GetComponent<MetaDataComponent>(action.Owner).EntityPrototype?.ID == id)
                    return action;
            }

            return null;
        }
    }

    [Test]
    public async Task KingDisorientsHumansAndCallsLarvaeToHisPosition()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { NoLoadTestPrototypes = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var actions = server.System<SharedActionsSystem>();
        var hives = server.System<MCSharedXenoHiveSystem>();
        var plasma = server.System<MCXenoPlasmaSystem>();
        var royal = server.System<MCXenoRoyalCommandSystem>();

        await server.WaitAssertion(() =>
        {
            var position = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var hive = entities.SpawnAtPosition("MCXenoHive", position);
            var king = entities.SpawnAtPosition("MCXenoKing", position);
            var victim = entities.SpawnAtPosition("MCMobHuman", new EntityCoordinates(map.Grid, 1.5f, 0.5f));
            hives.SetHive(king, hive);

            var pistol = entities.SpawnAtPosition("MCWeaponMK88", new EntityCoordinates(map.Grid, 1.5f, 0.5f));
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(victim, pistol), Is.True);
            var gun = entities.GetComponent<GunComponent>(pistol);
            var previousSpread = gun.MaxAngleModified;

            var offGuard = new MCXenoKingOffGuardActionEvent { Target = victim };
            actions.PerformAction(king, Find("MCActionXenoKingOffGuard"), offGuard, predicted: false);
            Assert.That(entities.HasComponent<MCXenoKingOffGuardedComponent>(victim), Is.True);
            Assert.That((gun.MaxAngleModified - previousSpread).Degrees, Is.EqualTo(14d).Within(0.001));
            Assert.That(plasma.GetPlasma(king), Is.EqualTo(1100f));

            var joins = server.System<MCXenoHiveJoinSystem>();
            Assert.That(royal.GetLarvaSpawnPoint(hive), Is.Null);
            Assert.That(joins.TryGetLarvaSpawnWindow(hive, out _), Is.False);
            var call = Find("MCActionXenoRoyalCall");
            actions.PerformAction(king, call, predicted: false);
            Assert.That(plasma.GetPlasma(king), Is.EqualTo(1100f));

            hives.AddBurrowedLarva(hive, 1);
            actions.PerformAction(king, call, predicted: false);
            Assert.That(royal.GetLarvaSpawnPoint(hive)?.Coordinates.EntityId, Is.EqualTo(king));
            Assert.That(joins.TryGetLarvaSpawnWindow(hive, out var deadline), Is.True);
            Assert.That(deadline, Is.EqualTo(server.Timing.CurTime + TimeSpan.FromSeconds(15)));
            Assert.That(plasma.GetPlasma(king), Is.EqualTo(700f));

            Entity<ActionComponent> Find(string id)
            {
                return actions.GetActions(king).Single(action =>
                    entities.GetComponent<MetaDataComponent>(action.Owner).EntityPrototype?.ID == id);
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task NightfallRestoresOnlyFlashlightsThatStayedOn()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { NoLoadTestPrototypes = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var actions = server.System<SharedActionsSystem>();
        var handheld = server.System<HandheldLightSystem>();
        var lights = server.System<SharedPointLightSystem>();
        var position = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
        EntityUid switchedOff = default;
        EntityUid keptOn = default;

        await server.WaitAssertion(() =>
        {
            var king = entities.SpawnAtPosition("MCXenoKing", position);
            switchedOff = entities.SpawnAtPosition("FlashlightLantern", position);
            keptOn = entities.SpawnAtPosition("FlashlightLantern", position);
            Assert.That(handheld.TurnOn(king, (switchedOff, entities.GetComponent<HandheldLightComponent>(switchedOff))),
                Is.True);
            Assert.That(handheld.TurnOn(king, (keptOn, entities.GetComponent<HandheldLightComponent>(keptOn))), Is.True);

            var nightfall = actions.GetActions(king).Single(action =>
                entities.GetComponent<MetaDataComponent>(action.Owner).EntityPrototype?.ID == "MCActionXenoKingNightfall");
            actions.PerformAction(king, nightfall, predicted: false);
            Assert.That(lights.TryGetLight(switchedOff, out var light) && !light.Enabled, Is.True);
            Assert.That(handheld.TurnOff((switchedOff, entities.GetComponent<HandheldLightComponent>(switchedOff))), Is.True);
        });

        await server.WaitRunTicks(pair.SecondsToTicks(10.5f));
        await server.WaitAssertion(() =>
        {
            Assert.That(lights.TryGetLight(switchedOff, out var offLight) && !offLight.Enabled, Is.True);
            Assert.That(lights.TryGetLight(keptOn, out var onLight) && onLight.Enabled, Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ShatteringRoarCannotDamageVehiclesThroughWalls()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { NoLoadTestPrototypes = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var maps = server.System<SharedMapSystem>();
        var actions = server.System<SharedActionsSystem>();
        EntityUid protectedBike = default;
        EntityUid exposedBike = default;

        await server.WaitAssertion(() =>
        {
            for (var x = 0; x < 6; x++)
            {
                for (var y = 0; y < 4; y++)
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
            }

            var king = entities.SpawnAtPosition("MCXenoKing", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            entities.SpawnAttachedTo("CMWallReinforcedAlmayer", new EntityCoordinates(map.Grid, 2.5f, 0.5f));
            protectedBike = entities.SpawnAtPosition("MCVehicleRiddenMotorbike", new EntityCoordinates(map.Grid, 4.5f, 0.5f));
            exposedBike = entities.SpawnAtPosition("MCVehicleRiddenMotorbike", new EntityCoordinates(map.Grid, 4.5f, 2.5f));

            var roar = actions.GetActions(king).Single(action =>
                entities.GetComponent<MetaDataComponent>(action.Owner).EntityPrototype?.ID == "MCActionXenoKingRoar");
            var target = new MCXenoKingRoarActionEvent { Target = new EntityCoordinates(map.Grid, 5.5f, 0.5f) };
            actions.PerformAction(king, roar, target, predicted: false);
        });

        await server.WaitRunTicks(pair.SecondsToTicks(3.5f));
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<DamageableComponent>(protectedBike).TotalDamage.Float(), Is.Zero);
            Assert.That(entities.GetComponent<DamageableComponent>(exposedBike).TotalDamage.Float(), Is.GreaterThan(0f));
        });

        await pair.CleanReturnAsync();
    }
}
