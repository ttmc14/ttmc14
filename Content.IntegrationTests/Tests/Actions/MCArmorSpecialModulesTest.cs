using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client._MC.Armor.Modules.Loki;
using Content.Client.Overlays;
using Content.Shared._MC.Armor.Modules.Core;
using Content.Shared._MC.Armor.Modules.Core.Components;
using Content.Shared._MC.Armor.Modules.Features.Binocular.Components;
using Content.Shared._MC.Armor.Modules.Features.Loki;
using Content.Shared._MC.Armor.Modules.Features.Thor;
using Content.Shared._MC.Mob.Stamina;
using Content.Shared._RMC14.MotionDetector;
using Content.Shared._RMC14.NightVision;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.HealthExaminable;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.Stealth.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.Actions;

[TestFixture]
public sealed class MCArmorSpecialModulesTest
{
    [Test]
    public async Task LokiProjectsThreeMovingDoublesAndCloaksForFourSeconds()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var client = pair.Client;
        var entities = server.EntMan;
        var actions = server.System<SharedActionsSystem>();
        var damageable = server.System<DamageableSystem>();
        var inventory = server.System<InventorySystem>();
        var modules = server.System<MCArmorModuleSharedSystem>();
        var transforms = server.System<SharedTransformSystem>();
        var session = server.PlayerMan.GetSessionById(client.Session!.UserId);
        var previous = session.AttachedEntity;
        var map = await pair.CreateTestMap();
        EntityUid wearer = default;
        var decoys = new List<EntityUid>();
        NetEntity[] netDecoys = [];
        Vector2 origin = default;

        await server.WaitAssertion(() =>
        {
            (wearer, _, _) = EquipModule(entities, inventory, modules, map.GridCoords, "MCArmorModuleLoki");
            server.PlayerMan.SetAttachedEntity(session, wearer);
            PerformAction(entities, actions, wearer, "MCActionModuleLoki");

            var query = entities.EntityQueryEnumerator<MCLokiDecoyComponent>();
            while (query.MoveNext(out var decoy, out var projection))
            {
                if (projection.Source == wearer)
                    decoys.Add(decoy);
            }

            Assert.That(decoys, Has.Count.EqualTo(3));
            Assert.That(entities.HasComponent<StealthComponent>(wearer), Is.True);
            netDecoys = decoys.Select(uid => entities.GetNetEntity(uid)).ToArray();
            origin = transforms.GetWorldPosition(wearer);
            var hit = new DamageSpecifier { DamageDict = { ["MCBrute"] = 5 } };
            Assert.That(damageable.TryChangeDamage(decoys[0], hit, ignoreResistances: true), Is.Null);
            var struck = entities.GetComponent<MCLokiDecoyComponent>(decoys[0]);
            Assert.That(struck.FlickerUntil, Is.GreaterThan(TimeSpan.Zero));
        });

        await pair.RunTicksSync(4);
        await server.WaitAssertion(() =>
        {
            var positions = decoys.Select(uid => transforms.GetWorldPosition(uid)).ToArray();
            Assert.That(positions.Distinct().Count(), Is.EqualTo(3));
            foreach (var position in positions)
                Assert.That(Vector2.Distance(position, origin), Is.InRange(0.05f, 0.8f));
        });

        await pair.RunTicksSync(6);
        await client.WaitAssertion(() =>
        {
            client.System<MCLokiDecoyVisualsSystem>().FrameUpdate(0);
            foreach (var netDecoy in netDecoys)
            {
                var localDecoy = client.EntMan.GetEntity(netDecoy);
                Assert.That(client.EntMan.GetComponent<SpriteComponent>(localDecoy).AllLayers, Is.Not.Empty);
            }
        });

        await pair.RunSeconds(2);
        await server.WaitAssertion(() => Assert.That(entities.HasComponent<StealthComponent>(wearer), Is.True));

        await pair.RunSeconds(2);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.HasComponent<StealthComponent>(wearer), Is.False);
            Assert.That(decoys.All(entities.EntityExists), Is.True);
        });

        var lastPositions = new Dictionary<EntityUid, Vector2>();
        var stopped = new HashSet<EntityUid>();
        var movedAfterStop = new HashSet<EntityUid>();
        for (var sample = 0; sample < 36; sample++)
        {
            await pair.RunSeconds(0.25f);
            await server.WaitAssertion(() =>
            {
                foreach (var decoy in decoys)
                {
                    var position = transforms.GetWorldPosition(decoy);
                    Assert.That(Vector2.Distance(position, origin), Is.LessThanOrEqualTo(2.01f));
                    if (lastPositions.TryGetValue(decoy, out var last))
                    {
                        var travel = Vector2.Distance(position, last);
                        if (travel < 0.001f)
                        {
                            stopped.Add(decoy);
                        }

                        if (travel > 0.1f && stopped.Contains(decoy))
                        {
                            movedAfterStop.Add(decoy);
                        }
                    }

                    lastPositions[decoy] = position;
                }
            });
        }

        Assert.That(movedAfterStop, Is.EquivalentTo(decoys));
        await pair.RunSeconds(3);
        await server.WaitAssertion(() => Assert.That(decoys.Any(entities.EntityExists), Is.False));
        await server.WaitPost(() => server.PlayerMan.SetAttachedEntity(session, previous));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ThorBlocksDamageAndMovementUntilTheLockExpires()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var client = pair.Client;
        var entities = server.EntMan;
        var actions = server.System<SharedActionsSystem>();
        var blocker = server.System<ActionBlockerSystem>();
        var damageable = server.System<DamageableSystem>();
        var stamina = server.System<MCStaminaSystem>();
        var inventory = server.System<InventorySystem>();
        var modules = server.System<MCArmorModuleSharedSystem>();
        var session = server.PlayerMan.GetSessionById(client.Session!.UserId);
        var previous = session.AttachedEntity;
        var map = await pair.CreateTestMap();
        EntityUid wearer = default;
        NetEntity netWearer = default;
        var damage = new DamageSpecifier { DamageDict = { ["MCBrute"] = 5 } };

        await server.WaitAssertion(() =>
        {
            (wearer, _, _) = EquipModule(entities, inventory, modules, map.GridCoords, "MCArmorModuleThor");
            server.PlayerMan.SetAttachedEntity(session, wearer);
            netWearer = entities.GetNetEntity(wearer);
            Assert.That(blocker.CanMove(wearer), Is.True);
            PerformAction(entities, actions, wearer, "MCActionModuleThor");
            Assert.That(entities.HasComponent<MCModuleThorLockedComponent>(wearer), Is.True);
            Assert.That(blocker.CanMove(wearer), Is.False);
            Assert.That(blocker.CanInteract(wearer, null), Is.False);
            Assert.That(damageable.TryChangeDamage(wearer, damage, ignoreResistances: true), Is.Null);
            var loss = stamina.GetLoss(wearer);
            stamina.ApplyDamage(wearer, 10);
            Assert.That(stamina.GetLoss(wearer), Is.EqualTo(loss));
        });

        await pair.RunTicksSync(10);
        await AssertShieldLayer(true);
        await pair.RunSeconds(6.5f);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.HasComponent<MCModuleThorLockedComponent>(wearer), Is.False);
            Assert.That(blocker.CanMove(wearer), Is.True);
            Assert.That(damageable.TryChangeDamage(wearer, damage, ignoreResistances: true), Is.Not.Null);
        });
        await AssertShieldLayer(false);
        await server.WaitPost(() => server.PlayerMan.SetAttachedEntity(session, previous));
        await pair.CleanReturnAsync();

        Task AssertShieldLayer(bool visible)
        {
            return client.WaitAssertion(() =>
            {
                var localWearer = client.EntMan.GetEntity(netWearer);
                var sprite = client.EntMan.GetComponent<SpriteComponent>(localWearer);
                var hasShield = client.System<SpriteSystem>()
                    .TryGetLayer((localWearer, sprite), "mc-thor-armor-lock", out var layer, logMissing: false);
                Assert.That(hasShield, Is.EqualTo(visible));
                if (visible)
                {
                    Assert.That(layer?.ShaderPrototype?.Id, Is.EqualTo("MCThorArmorLock"));
                }
            });
        }
    }

    [Test]
    public async Task PlutoConcealsHealthFromXenosWhileInstalledAndWorn()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var actions = server.System<SharedActionsSystem>();
        var inventory = server.System<InventorySystem>();
        var modules = server.System<MCArmorModuleSharedSystem>();
        var health = server.System<HealthExaminableSystem>();
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var (wearer, armor, pluto) = EquipModule(
                entities, inventory, modules, map.GridCoords, "MCArmorModulePluto", "MCArmorModularJaegerExt");
            var xeno = entities.SpawnEntity("MCXenoDrone", map.GridCoords);
            var marine = entities.SpawnEntity("MCMobHuman", map.GridCoords);

            Assert.That(health.CanExamineHealth(wearer, xeno), Is.False);
            Assert.That(health.CanExamineHealth(wearer, marine), Is.True);
            Assert.That(actions.GetActions(wearer).Any(action =>
                entities.GetComponent<MetaDataComponent>(action).EntityPrototype?.ID == "MCActionModuleMedicalScan"),
                Is.True);

            Assert.That(inventory.TryUnequip(wearer, "outerClothing", force: true), Is.True);
            Assert.That(health.CanExamineHealth(wearer, xeno), Is.True);
            Assert.That(inventory.TryEquip(wearer, armor, "outerClothing", force: true), Is.True);
            Assert.That(health.CanExamineHealth(wearer, xeno), Is.False);

            var modularArmor = (armor, entities.GetComponent<MCArmorModularClothingComponent>(armor));
            var backup = entities.SpawnEntity("MCArmorModulePluto", map.GridCoords);
            var backupModule = (backup, entities.GetComponent<MCArmorModuleComponent>(backup));
            Assert.That(modules.TryAttachModuleToAnySlot(modularArmor, backupModule, wearer), Is.True);
            modules.DetachSpecificModule(
                modularArmor, (pluto, entities.GetComponent<MCArmorModuleComponent>(pluto)), wearer);
            Assert.That(health.CanExamineHealth(wearer, xeno), Is.False);

            modules.DetachSpecificModule(modularArmor, backupModule, wearer);
            Assert.That(health.CanExamineHealth(wearer, xeno), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PlutoHidesTheWoundedWearersHealthBarOnTheXenoClient()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var client = pair.Client;
        var entities = server.EntMan;
        var inventory = server.System<InventorySystem>();
        var modules = server.System<MCArmorModuleSharedSystem>();
        var damageable = server.System<DamageableSystem>();
        var overlays = client.ResolveDependency<IOverlayManager>();
        var session = server.PlayerMan.GetSessionById(client.Session!.UserId);
        var previous = session.AttachedEntity;
        var map = await pair.CreateTestMap();
        EntityUid wearer = default;
        NetEntity netWearer = default;

        await server.WaitAssertion(() =>
        {
            (wearer, _, _) = EquipModule(entities, inventory, modules, map.GridCoords, "MCArmorModulePluto");
            var hit = new DamageSpecifier { DamageDict = { ["MCBrute"] = 30 } };
            damageable.TryChangeDamage(wearer, hit, ignoreResistances: true);
            netWearer = entities.GetNetEntity(wearer);
            var xeno = entities.SpawnEntity("MCXenoDrone", map.GridCoords);
            server.PlayerMan.SetAttachedEntity(session, xeno);
        });

        await pair.RunTicksSync(12);
        await client.WaitAssertion(() => AssertHealthBar(false));
        await server.WaitAssertion(() => Assert.That(inventory.TryUnequip(wearer, "outerClothing", force: true), Is.True));
        await pair.RunTicksSync(12);
        await client.WaitAssertion(() => AssertHealthBar(true));
        await server.WaitPost(() => server.PlayerMan.SetAttachedEntity(session, previous));
        await pair.CleanReturnAsync();

        void AssertHealthBar(bool visible)
        {
            var local = client.EntMan;
            var target = local.GetEntity(netWearer);
            var overlay = overlays.GetOverlay<EntityHealthBarOverlay>();
            var progress = overlay.GetHealthBarProgress(target, local.GetComponent<MobStateComponent>(target),
                local.GetComponent<DamageableComponent>(target), local.GetComponent<MobThresholdsComponent>(target));
            Assert.That(progress.HasValue, Is.EqualTo(visible));
        }
    }

    [Test]
    public async Task PlutoTransfersMedicationFromBottleAndInjectsItIntoBloodstream()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var actions = server.System<SharedActionsSystem>();
        var inventory = server.System<InventorySystem>();
        var modules = server.System<MCArmorModuleSharedSystem>();
        var hands = server.System<SharedHandsSystem>();
        var solutions = server.System<SharedSolutionContainerSystem>();
        var map = await pair.CreateTestMap();
        EntityUid wearer = default;
        EntityUid pluto = default;

        await server.WaitAssertion(() =>
        {
            (wearer, _, pluto) = EquipModule(entities, inventory, modules, map.GridCoords, "MCArmorModulePluto");
            var bottle = entities.SpawnEntity("MCBottleBicaridine", map.GridCoords);
            Assert.That(hands.TryPickupAnyHand(wearer, bottle), Is.True);
            PerformAction(entities, actions, wearer, "MCActionModuleInjectorTransfer");
        });

        await server.WaitRunTicks(40);
        await server.WaitAssertion(() =>
        {
            Assert.That(solutions.TryGetSolution(pluto, "medication", out _, out var reservoir), Is.True);
            Assert.That(reservoir!.GetTotalPrototypeQuantity("MCBicaridine").Float(), Is.EqualTo(30));

            PerformAction(entities, actions, wearer, "MCActionModuleInjectorInject");
            Assert.That(reservoir.Volume.Float(), Is.Zero);
            Assert.That(solutions.TryGetSolution(wearer, BloodstreamComponent.DefaultChemicalsSolutionName,
                out _, out var chemicals), Is.True);
            Assert.That(chemicals!.GetTotalPrototypeQuantity("MCBicaridine").Float(), Is.EqualTo(30));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HelmetModulesReleaseTheirEffectsWhenUnequipped()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var actions = server.System<SharedActionsSystem>();
        var inventory = server.System<InventorySystem>();
        var modules = server.System<MCArmorModuleSharedSystem>();
        var detectors = server.System<MotionDetectorSystem>();
        var map = await pair.CreateTestMap();
        const string helmet = "MCArmorHelmetModularJaegerInfantry";
        EntityUid freyrWearer = default;
        EntityUid nightVisionWearer = default;
        EntityUid sensorHelmet = default;

        await server.WaitAssertion(() =>
        {
            (freyrWearer, _, _) = EquipModule(entities, inventory, modules, map.GridCoords,
                "MCArmorModuleHelmetArtemisMk2", helmet, "head");
            PerformAction(entities, actions, freyrWearer, "MCActionModuleToggleBinocular");
            Assert.That(entities.HasComponent<MCModuleBinocularActiveComponent>(freyrWearer), Is.True);
            Assert.That(inventory.TryUnequip(freyrWearer, "head", force: true), Is.True);

            (nightVisionWearer, _, _) = EquipModule(entities, inventory, modules, map.GridCoords,
                "MCArmorModuleHelmetNightVision", helmet, "head");
            PerformAction(entities, actions, nightVisionWearer, "CMActionToggleScoutVision");
            Assert.That(entities.HasComponent<NightVisionComponent>(nightVisionWearer), Is.True);
            Assert.That(inventory.TryUnequip(nightVisionWearer, "head", force: true), Is.True);

            var (sensorWearer, armor, _) = EquipModule(entities, inventory, modules, map.GridCoords,
                "MCArmorModuleHelmetMotionDetector", helmet, "head");
            sensorHelmet = armor;
            PerformAction(entities, actions, sensorWearer, "RMCActionToggleMotionDetector");
            Assert.That(detectors.IsEnabled(sensorHelmet), Is.True);
            Assert.That(inventory.TryUnequip(sensorWearer, "head", force: true), Is.True);
        });

        await server.WaitRunTicks(1);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.HasComponent<MCModuleBinocularActiveComponent>(freyrWearer), Is.False);
            Assert.That(entities.HasComponent<NightVisionComponent>(nightVisionWearer), Is.False);
            Assert.That(detectors.IsEnabled(sensorHelmet), Is.False);
        });

        await pair.CleanReturnAsync();
    }

    private static (EntityUid Wearer, EntityUid Armor, EntityUid Module) EquipModule(
        IEntityManager entities,
        InventorySystem inventory,
        MCArmorModuleSharedSystem modules,
        EntityCoordinates position,
        EntProtoId prototype,
        string armorPrototype = "MCArmorModularJaegerInfantry",
        string slot = "outerClothing")
    {
        var wearer = entities.SpawnEntity("MCMobHuman", position);
        var armor = entities.SpawnEntity(armorPrototype, position);
        var module = entities.SpawnEntity(prototype, position);
        Assert.That(inventory.TryEquip(wearer, armor, slot, force: true), Is.True);
        Assert.That(modules.TryAttachModuleToAnySlot(
            (armor, entities.GetComponent<MCArmorModularClothingComponent>(armor)),
            (module, entities.GetComponent<MCArmorModuleComponent>(module)),
            wearer), Is.True);
        return (wearer, armor, module);
    }

    private static void PerformAction(
        IEntityManager entities, SharedActionsSystem actions, EntityUid wearer, EntProtoId prototype)
    {
        var action = actions.GetActions(wearer).Single(action =>
            entities.GetComponent<MetaDataComponent>(action).EntityPrototype?.ID == prototype.Id);
        actions.PerformAction(wearer, action, predicted: false);
    }
}
