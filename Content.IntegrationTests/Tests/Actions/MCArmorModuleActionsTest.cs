using System.Linq;
using System.Numerics;
using Content.Client._MC.Armor.Modules.Vali;
using Content.Client._MC.Guidebook.UI.Components;
using Content.Client._MC.Medical.Scanner;
using Content.Client._MC.UI.Controls;
using Content.Client._RMC14.Medical.Scanner;
using Content.Client.Actions;
using Content.Client.Guidebook;
using Content.Client.Guidebook.Richtext;
using Content.Client.Popups;
using Content.Client.UserInterface.Controls;
using Content.Shared._MC.Armor.Modules.Core;
using Content.Shared._MC.Armor.Modules.Core.Components;
using Content.Shared._MC.Armor.Modules.Features.Vali;
using Content.Shared._MC.Armor.Modules.Features.Vali.Components;
using Content.Shared._MC.Mob.Stamina;
using Content.Shared._MC.Weapon.Vali.Events;
using Content.Shared._MC.Weapon.Vali.Ui;
using Content.Shared._RMC14.Medical.Scanner;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Examine;
using Content.Shared.Guidebook;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.Actions;

[TestFixture]
public sealed class MCArmorModuleActionsTest
{
    private static readonly EntProtoId ArmorAction = "ActionToggleLight";

    [TestPrototypes]
    private const string FilledValiPrototype = """
        - type: entity
          id: MCValiRadialTestModule
          parent: MCArmorModuleValiChemical
          components:
          - type: MCModuleVali
            resource: 100
        """;

    [TestPrototypes]
    private const string NecrosisValiPrototype = """
        - type: entity
          id: MCValiNecrosisTestModule
          parent: MCArmorModuleValiChemical
          components:
          - type: MCModuleVali
            resource: 100
            necrosisWarningThreshold: 1
            necrosisDangerThreshold: 2
            necrosisThreshold: 3
            necrosisDamage: 0
            rechargeTime: 2
        """;

    [TestPrototypes]
    private const string ComponentGrantPrototype = """
        - type: entity
          id: MCValiTestComponentActionModule
          parent: MCArmorModuleValiChemical
          components:
          - type: MCArmorModule
            components:
            - type: MCArmorAbilityExplode
        """;

    [TestPrototypes]
    private const string InjectorModulePrototype = """
        - type: entity
          id: MCTestArmorInjector
          parent: MCArmorModuleValkyrieAutomedical
          components:
          - type: MCModuleInjector
            transferTime: 0.5
            transferAmount: 30
            injectionLimit: 10
          - type: SolutionContainerManager
            solutions:
              medication:
                maxVol: 30
        """;

    [Test]
    public async Task ValiActionsFollowModuleBetweenArmorSuits()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.ResolveDependency<IEntityManager>();
        var inventory = server.System<InventorySystem>();
        var modules = server.System<MCArmorModuleSharedSystem>();
        var actions = server.System<SharedActionsSystem>();
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var wearer = entities.SpawnEntity("MobHuman", map.GridCoords);
            var firstArmor = entities.SpawnEntity("MCArmorModularJaegerInfantry", map.GridCoords);
            var secondArmor = entities.SpawnEntity("MCArmorModularJaegerInfantry", map.GridCoords);
            var module = entities.SpawnEntity("MCArmorModuleValiChemical", map.GridCoords);
            var vali = (module, entities.GetComponent<MCArmorModuleComponent>(module));
            var firstModular = (firstArmor, entities.GetComponent<MCArmorModularClothingComponent>(firstArmor));
            var secondModular = (secondArmor, entities.GetComponent<MCArmorModularClothingComponent>(secondArmor));

            Assert.That(inventory.TryEquip(wearer, firstArmor, "outerClothing", force: true), Is.True);
            var armorAction = actions.AddAction(wearer, ArmorAction, firstArmor);
            Assert.That(armorAction, Is.Not.Null);
            var firstBaseline = GetArmorActions(firstArmor);

            Assert.That(modules.TryAttachModuleToAnySlot(firstModular, vali, wearer), Is.True);
            Assert.That(entities.HasComponent<MCValiWearerComponent>(wearer), Is.True);
            var firstInstalled = GetArmorActions(firstArmor);
            var granted = firstInstalled.Except(firstBaseline).ToArray();
            Assert.That(granted, Has.Length.EqualTo(6));
            Assert.That(firstInstalled, Is.EquivalentTo(firstBaseline.Concat(granted)));

            modules.DetachSpecificModule(firstModular, vali, wearer);
            Assert.That(entities.HasComponent<MCValiWearerComponent>(wearer), Is.False);
            Assert.That(GetArmorActions(firstArmor), Is.EquivalentTo(firstBaseline));
            Assert.That(inventory.TryUnequip(wearer, "outerClothing", force: true), Is.True);
            Assert.That(inventory.TryEquip(wearer, secondArmor, "outerClothing", force: true), Is.True);
            var secondBaseline = GetArmorActions(secondArmor);
            Assert.That(modules.TryAttachModuleToAnySlot(secondModular, vali, wearer), Is.True);
            Assert.That(GetArmorActions(secondArmor), Is.EquivalentTo(secondBaseline.Concat(granted)));

            Assert.That(inventory.TryUnequip(wearer, "outerClothing", force: true), Is.True);
            Assert.That(GetArmorActions(secondArmor), Is.Empty);
            Assert.That(entities.HasComponent<MCValiWearerComponent>(wearer), Is.False);
            Assert.That(inventory.TryEquip(wearer, secondArmor, "outerClothing", force: true), Is.True);
            Assert.That(GetArmorActions(secondArmor), Is.EquivalentTo(secondBaseline.Concat(granted)));

            EntityUid[] GetArmorActions(EntityUid armor)
            {
                return actions.GetActions(wearer)
                    .Where(action => action.Comp.Container == armor)
                    .Select(action => action.Owner)
                    .ToArray();
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ArmorReconcilesActionsFromComponentsInstalledByModules()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var inventory = server.System<InventorySystem>();
        var modules = server.System<MCArmorModuleSharedSystem>();
        var actions = server.System<SharedActionsSystem>();
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var wearer = entities.SpawnEntity("MobHuman", map.GridCoords);
            var armor = entities.SpawnEntity("MCArmorModularJaegerInfantry", map.GridCoords);
            var module = entities.SpawnEntity("MCValiTestComponentActionModule", map.GridCoords);
            var modular = (armor, entities.GetComponent<MCArmorModularClothingComponent>(armor));
            var vali = (module, entities.GetComponent<MCArmorModuleComponent>(module));

            Assert.That(inventory.TryEquip(wearer, armor, "outerClothing", force: true), Is.True);
            Assert.That(modules.TryAttachModuleToAnySlot(modular, vali, wearer), Is.True);
            Assert.That(HasComponentAction(), Is.True);
            modules.DetachSpecificModule(modular, vali, wearer);
            Assert.That(HasComponentAction(), Is.False);

            bool HasComponentAction()
            {
                return actions.GetActions(wearer).Any(action => action.Comp.Container == armor &&
                    entities.GetComponent<MetaDataComponent>(action).EntityPrototype?.ID == "MCActionArmorExplode");
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ArmorInjectorTransfersAndInjectsWithoutVali()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var actions = server.System<SharedActionsSystem>();
        var inventory = server.System<InventorySystem>();
        var modules = server.System<MCArmorModuleSharedSystem>();
        var hands = server.System<SharedHandsSystem>();
        var solutions = server.System<SharedSolutionContainerSystem>();
        var examine = server.System<ExamineSystemShared>();
        var map = await pair.CreateTestMap();
        EntityUid wearer = default;
        EntityUid module = default;
        EntityUid bottle = default;
        EntityUid emptyBottle = default;

        await server.WaitAssertion(() =>
        {
            wearer = entities.SpawnEntity("MCMobHuman", map.GridCoords);
            var armor = entities.SpawnEntity("MCArmorModularJaegerInfantry", map.GridCoords);
            module = entities.SpawnEntity("MCTestArmorInjector", map.GridCoords);
            bottle = entities.SpawnEntity("MCBottleBicaridine", map.GridCoords);
            emptyBottle = entities.SpawnEntity("MCBottleEmpty", map.GridCoords);

            Assert.That(inventory.TryEquip(wearer, armor, "outerClothing", force: true), Is.True);
            Assert.That(modules.TryAttachModuleToAnySlot(
                (armor, entities.GetComponent<MCArmorModularClothingComponent>(armor)),
                (module, entities.GetComponent<MCArmorModuleComponent>(module)), wearer), Is.True);
            Assert.That(hands.TryPickupAnyHand(wearer, bottle), Is.True);
            Perform("MCActionModuleInjectorTransfer");
        });

        await server.WaitRunTicks(40);
        await server.WaitAssertion(() =>
        {
            Assert.That(solutions.TryGetSolution(module, "medication", out _, out var reservoir), Is.True);
            Assert.That(reservoir!.Volume.Float(), Is.EqualTo(30));
            var reserveText = Loc.GetString("mc-module-injector-reservoir", ("amount", 30), ("capacity", 30));
            Assert.That(examine.GetExamineText(wearer, wearer).ToString(), Does.Contain(reserveText));
            Perform("MCActionModuleInjectorInject");
            Assert.That(reservoir.Volume.Float(), Is.EqualTo(20));
            Assert.That(solutions.TryGetSolution(wearer, BloodstreamComponent.DefaultChemicalsSolutionName,
                out _, out var chemicals), Is.True);
            Assert.That(chemicals!.GetTotalPrototypeQuantity("MCBicaridine").Float(), Is.EqualTo(10));

            Assert.That(hands.TryDrop(wearer, bottle), Is.True);
            Assert.That(hands.TryPickupAnyHand(wearer, emptyBottle), Is.True);
            Perform("MCActionModuleInjectorTransfer");
        });

        await server.WaitRunTicks(40);
        await server.WaitAssertion(() =>
        {
            Assert.That(solutions.TryGetSolution(module, "medication", out _, out var reservoir), Is.True);
            Assert.That(reservoir!.Volume.Float(), Is.Zero);
            Assert.That(solutions.TryGetRefillableSolution(emptyBottle, out _, out var contents), Is.True);
            Assert.That(contents!.GetTotalPrototypeQuantity("MCBicaridine").Float(), Is.EqualTo(20));
        });
        await pair.CleanReturnAsync();

        void Perform(string prototype)
        {
            var action = actions.GetActions(wearer)
                .Single(action => entities.GetComponent<MetaDataComponent>(action).EntityPrototype?.ID == prototype);
            actions.PerformAction(wearer, action, predicted: false);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ValiUsesTheLinkedHarvesterAndShutsOffWhenArmorIsRemoved(bool syncInjection)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.ResolveDependency<IEntityManager>();
        var inventory = server.System<InventorySystem>();
        var modules = server.System<MCArmorModuleSharedSystem>();
        var actions = server.System<SharedActionsSystem>();
        var hands = server.System<SharedHandsSystem>();
        var ui = server.System<SharedUserInterfaceSystem>();
        var solutions = server.System<SharedSolutionContainerSystem>();
        var stamina = server.System<MCStaminaSystem>();
        var map = await pair.CreateTestMap();
        EntityUid wearer = default;
        EntityUid weapon = default;
        EntityUid otherWeapon = default;
        EntityUid module = default;
        EntityUid bottle = default;
        EntityUid target = default;

        await server.WaitAssertion(() =>
        {
            wearer = entities.SpawnEntity("MCMobHuman", map.GridCoords);
            var armor = entities.SpawnEntity("MCArmorModularJaegerInfantry", map.GridCoords);
            module = entities.SpawnEntity("MCArmorModuleValiChemical", map.GridCoords);
            weapon = entities.SpawnEntity("MCMeleeWeaponValiSword", map.GridCoords);
            otherWeapon = entities.SpawnEntity("MCMeleeWeaponValiSword", map.GridCoords);
            bottle = entities.SpawnEntity("MCBottleBicaridine", map.GridCoords);
            target = entities.SpawnEntity("MCXenoRunner", map.GridCoords.Offset(new Vector2(2, 0)));
            var modular = (armor, entities.GetComponent<MCArmorModularClothingComponent>(armor));
            var vali = (module, entities.GetComponent<MCArmorModuleComponent>(module));
            Assert.That(inventory.TryEquip(wearer, armor, "outerClothing", force: true), Is.True);
            Assert.That(modules.TryAttachModuleToAnySlot(modular, vali, wearer), Is.True);
            Assert.That(hands.TryPickupAnyHand(wearer, bottle), Is.True);

            Assert.That(ui.TryOpenUi(module, MCValiUi.Key, target), Is.False);
            Perform("MCActionModuleValiSettings");
            Assert.That(ui.IsUiOpen(module, MCValiUi.Key, wearer), Is.True);
            Assert.That(ui.TryGetUiState<MCValiUiState>(module, MCValiUi.Key, out var settings), Is.True);
            Assert.That(settings!.Cost, Is.EqualTo(4));
            Assert.That(settings.SyncInjectionWithBoost, Is.True);
            if (!syncInjection)
            {
                ui.RaiseUiMessage(module, MCValiUi.Key,
                    new MCValiSettingMessage(MCValiSetting.ToggleInjection) { Actor = wearer });
            }

            ui.RaiseUiMessage(module, MCValiUi.Key,
                new MCValiSettingMessage(MCValiSetting.SwitchTier) { Actor = wearer });
            Assert.That(ui.TryGetUiState<MCValiUiState>(module, MCValiUi.Key, out settings), Is.True);
            Assert.That(settings!.Cost, Is.EqualTo(10));
            Perform("MCActionModuleInjectorTransfer");
        });

        await server.WaitRunTicks(40);
        await server.WaitAssertion(() =>
        {
            Assert.That(solutions.TryGetSolution(module, "medication", out _, out var reservoir), Is.True);
            Assert.That(reservoir!.Volume.Float(), Is.EqualTo(30));
            Assert.That(hands.TryDrop(wearer, bottle), Is.True);
            Assert.That(hands.TryPickupAnyHand(wearer, weapon), Is.True);
            Perform("MCActionModuleValiConnect");
        });

        await server.WaitRunTicks(70);
        await server.WaitAssertion(() =>
        {
            var vali = entities.GetComponent<MCModuleValiComponent>(module);
            var indicator = entities.GetComponent<MCValiWearerComponent>(wearer);
            Assert.That(vali.ConnectedWeaponUid, Is.EqualTo(weapon));

            RaiseHit(otherWeapon);
            Assert.That(vali.Resource, Is.Zero);
            Assert.That(indicator.Fill, Is.Zero);

            var rejectedBoost = Perform("MCActionModuleValiBoost");
            Assert.That(vali.Boosted, Is.False);
            Assert.That(entities.HasComponent<MCValiActiveBoostComponent>(module), Is.False);
            Assert.That(rejectedBoost.Comp.Toggled, Is.False);
            Assert.That(rejectedBoost.Comp.Cooldown, Is.Null);
            Assert.That(solutions.TryGetSolution(module, "medication", out _, out var reservoir), Is.True);
            Assert.That(reservoir!.Volume.Float(), Is.EqualTo(30));

            RaiseHit(weapon);
            Assert.That(vali.Resource, Is.EqualTo(21));
            Assert.That(indicator.Fill, Is.EqualTo(vali.Resource / vali.ResourceMax));
            stamina.ApplyDamage(wearer, 60);
            Assert.That(stamina.GetLoss(wearer), Is.EqualTo(60));
            Perform("MCActionModuleValiBoost");
            Assert.That(vali.Boosted, Is.True);
            Assert.That(reservoir.Volume.Float(), Is.EqualTo(syncInjection ? 0 : 30));
            Assert.That(solutions.TryGetSolution(wearer, BloodstreamComponent.DefaultChemicalsSolutionName,
                out _, out var chemicals), Is.True);
            Assert.That(chemicals!.GetTotalPrototypeQuantity("MCBicaridine").Float(),
                Is.EqualTo(syncInjection ? 30 : 0));
            var active = entities.GetComponent<MCValiActiveBoostComponent>(module);
            Assert.That(active.BruteMultiplier, Is.EqualTo(syncInjection ? 1.1f : 1f));
        });

        await server.WaitRunTicks(40);
        await server.WaitAssertion(() =>
        {
            var vali = entities.GetComponent<MCModuleValiComponent>(module);
            Assert.That(vali.Resource, Is.EqualTo(21));
            Assert.That(stamina.GetLoss(wearer), Is.EqualTo(60));
            // Isolate the module's recovery from passive stamina regeneration.
            stamina.UpdateTimer(wearer);
        });

        await server.WaitRunTicks(40);
        await server.WaitAssertion(() =>
        {
            var vali = entities.GetComponent<MCModuleValiComponent>(module);
            Assert.That(vali.Resource, Is.EqualTo(11));
            Assert.That(stamina.GetLoss(wearer), Is.InRange(53f, 54f));
            Assert.That(inventory.TryUnequip(wearer, "outerClothing", force: true), Is.True);
            Assert.That(ui.IsUiOpen(module, MCValiUi.Key, wearer), Is.False);
            Assert.That(vali.Boosted, Is.False);
            Assert.That(vali.ConnectedWeaponUid, Is.Null);
            Assert.That(entities.HasComponent<UnremoveableComponent>(weapon), Is.False);
        });
        await pair.CleanReturnAsync();

        Entity<ActionComponent> Perform(string prototype)
        {
            var action = actions.GetActions(wearer)
                .Single(action => entities.GetComponent<MetaDataComponent>(action).EntityPrototype?.ID == prototype);
            actions.PerformAction(wearer, action, predicted: false);
            return action;
        }

        void RaiseHit(EntityUid hitWeapon)
        {
            var hit = new MCWeaponValiMeleeHitEvent(wearer, [target]);
            entities.EventBus.RaiseLocalEvent(hitWeapon, ref hit);
        }
    }

    [Test]
    public async Task ValiAnalyzerCanReopenAfterClosingAndMovingTheModule()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var client = pair.Client;
        var entities = server.EntMan;
        var inventory = server.System<InventorySystem>();
        var modules = server.System<MCArmorModuleSharedSystem>();
        var serverUi = server.System<SharedUserInterfaceSystem>();
        var clientUi = client.ResolveDependency<IUserInterfaceManager>();
        var map = await pair.CreateTestMap();
        var session = server.PlayerMan.GetSessionById(client.Session!.UserId);
        var previous = session.AttachedEntity;
        EntityUid wearer = default, secondWearer = default, firstArmor = default, secondArmor = default;
        Entity<MCArmorModuleComponent> module = default;
        NetEntity netModule = default;

        await server.WaitAssertion(() =>
        {
            wearer = entities.SpawnEntity("MCMobHuman", map.GridCoords);
            secondWearer = entities.SpawnEntity("MCMobHuman", map.GridCoords);
            firstArmor = entities.SpawnEntity("MCArmorModularJaegerInfantry", map.GridCoords);
            secondArmor = entities.SpawnEntity("MCArmorModularJaegerInfantry", map.GridCoords);
            var moduleUid = entities.SpawnEntity("MCArmorModuleValiChemical", map.GridCoords);
            module = (moduleUid, entities.GetComponent<MCArmorModuleComponent>(moduleUid));
            netModule = entities.GetNetEntity(module);
            server.PlayerMan.SetAttachedEntity(session, wearer);
            Assert.That(inventory.TryEquip(wearer, firstArmor, "outerClothing", force: true), Is.True);
            Assert.That(modules.TryAttachModuleToAnySlot(GetArmor(firstArmor), module, wearer), Is.True);
        });

        await pair.RunTicksSync(10);
        await OpenAnalyzer(wearer);
        await pair.RunSeconds(3);
        await client.WaitAssertion(() => clientUi.WindowRoot.Children.OfType<HealthScannerWindow>().Single().Close());
        await pair.RunTicksSync(10);
        await server.WaitAssertion(() =>
        {
            Assert.That(serverUi.IsUiOpen(module.Owner, HealthScannerUIKey.Key, wearer), Is.False);
            Assert.That(entities.GetComponent<HealthScannerComponent>(module).Target, Is.Null);
        });

        await OpenAnalyzer(wearer);
        await server.WaitAssertion(() =>
        {
            Assert.That(inventory.TryUnequip(wearer, "outerClothing", force: true), Is.True);
            Assert.That(serverUi.IsUiOpen(module.Owner, HealthScannerUIKey.Key, wearer), Is.False);
            Assert.That(serverUi.TryGetUiState<HealthScannerBuiState>(module.Owner, HealthScannerUIKey.Key, out _),
                Is.False);
        });

        await pair.RunTicksSync(10);
        await client.WaitAssertion(() =>
            Assert.That(clientUi.WindowRoot.Children.OfType<HealthScannerWindow>(), Is.Empty));
        await server.WaitAssertion(() =>
        {
            modules.DetachSpecificModule(GetArmor(firstArmor), module, wearer);
            Assert.That(inventory.TryEquip(secondWearer, secondArmor, "outerClothing", force: true), Is.True);
            Assert.That(modules.TryAttachModuleToAnySlot(GetArmor(secondArmor), module, secondWearer), Is.True);
            server.PlayerMan.SetAttachedEntity(session, secondWearer);
        });

        await pair.RunTicksSync(10);
        await OpenAnalyzer(secondWearer);
        await server.WaitAssertion(() =>
        {
            modules.DetachSpecificModule(GetArmor(secondArmor), module, secondWearer);
            Assert.That(serverUi.IsUiOpen(module.Owner, HealthScannerUIKey.Key, secondWearer), Is.False);
            server.PlayerMan.SetAttachedEntity(session, previous);
        });
        await pair.CleanReturnAsync();

        Entity<MCArmorModularClothingComponent> GetArmor(EntityUid armor)
        {
            return (armor, entities.GetComponent<MCArmorModularClothingComponent>(armor));
        }

        async Task OpenAnalyzer(EntityUid patient)
        {
            await client.WaitPost(() =>
            {
                var localActions = client.System<ActionsSystem>();
                var localUser = client.PlayerMan.LocalEntity!.Value;
                var action = localActions.GetActions(localUser).Single(action =>
                    client.EntMan.GetComponent<MetaDataComponent>(action).EntityPrototype?.ID ==
                    "MCActionModuleMedicalScan");
                localActions.TriggerAction(action);
            });
            await pair.RunTicksSync(10);
            await server.WaitAssertion(() =>
            {
                Assert.That(serverUi.IsUiOpen(module.Owner, HealthScannerUIKey.Key, patient), Is.True);
                Assert.That(serverUi.TryGetUiState<HealthScannerBuiState>(module.Owner, HealthScannerUIKey.Key,
                    out var scan), Is.True);
                Assert.That(scan!.ScanState.Target, Is.EqualTo(entities.GetNetEntity(patient)));
            });
            await client.WaitAssertion(() =>
            {
                var localUi = client.System<SharedUserInterfaceSystem>();
                var localModule = client.EntMan.GetEntity(netModule);
                Assert.That(localUi.TryGetOpenUi<MCHealthScannerBui>(localModule, HealthScannerUIKey.Key, out var bui),
                    Is.True);
                Assert.That(bui!.IsOpened, Is.True);
                Assert.That(clientUi.WindowRoot.Children.OfType<HealthScannerWindow>().Single().IsOpen, Is.True);
            });
        }
    }

    [Test]
    public async Task ValiNecrosisOverlayFollowsTheDangerousBoostStages()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var client = pair.Client;
        var entities = server.EntMan;
        var inventory = server.System<InventorySystem>();
        var modules = server.System<MCArmorModuleSharedSystem>();
        var actions = server.System<SharedActionsSystem>();
        var overlays = client.ResolveDependency<IOverlayManager>();
        var prototypes = client.ResolveDependency<IPrototypeManager>();
        var map = await pair.CreateTestMap();
        var session = server.PlayerMan.GetSessionById(client.Session!.UserId);
        var previous = session.AttachedEntity;
        EntityUid wearer = default;
        NetEntity netWearer = default;

        await server.WaitAssertion(() =>
        {
            wearer = entities.SpawnEntity("MCMobHuman", map.GridCoords);
            var armor = entities.SpawnEntity("MCArmorModularJaegerInfantry", map.GridCoords);
            var module = entities.SpawnEntity("MCValiNecrosisTestModule", map.GridCoords);
            server.PlayerMan.SetAttachedEntity(session, wearer);
            netWearer = entities.GetNetEntity(wearer);
            Assert.That(inventory.TryEquip(wearer, armor, "outerClothing", force: true), Is.True);
            Assert.That(modules.TryAttachModuleToAnySlot(
                (armor, entities.GetComponent<MCArmorModularClothingComponent>(armor)),
                (module, entities.GetComponent<MCArmorModuleComponent>(module)), wearer), Is.True);
            ToggleBoost();
        });

        await pair.RunSeconds(1.5f);
        await AssertClientEffect(false);
        await client.WaitAssertion(() =>
        {
            Assert.That(overlays.HasOverlay<MCValiNecrosisOverlay>(), Is.True);
            Assert.That(prototypes.TryIndex<ShaderPrototype>("MCValiNecrosis", out _), Is.True);
        });

        await pair.RunSeconds(1);
        await AssertClientEffect(true);
        var startedAt = TimeSpan.Zero;
        await client.WaitAssertion(() =>
        {
            var localWearer = client.EntMan.GetEntity(netWearer);
            startedAt = client.EntMan.GetComponent<MCValiNecrosisEffectComponent>(localWearer).StartedAt;
            Assert.That(startedAt, Is.GreaterThan(TimeSpan.Zero));
        });

        await pair.RunSeconds(1);
        await client.WaitAssertion(() =>
        {
            var localWearer = client.EntMan.GetEntity(netWearer);
            var effect = client.EntMan.GetComponent<MCValiNecrosisEffectComponent>(localWearer);
            Assert.That(effect.StartedAt, Is.EqualTo(startedAt));
        });

        await server.WaitAssertion(ToggleBoost);
        await pair.RunTicksSync(10);
        await AssertClientEffect(false);

        await pair.RunSeconds(2);
        await server.WaitAssertion(ToggleBoost);
        await pair.RunSeconds(2.5f);
        await AssertClientEffect(true);

        await server.WaitAssertion(() =>
            Assert.That(inventory.TryUnequip(wearer, "outerClothing", force: true), Is.True));
        await pair.RunTicksSync(10);
        await AssertClientEffect(false);

        await server.WaitPost(() => server.PlayerMan.SetAttachedEntity(session, previous));
        await pair.CleanReturnAsync();

        void ToggleBoost()
        {
            var boost = actions.GetActions(wearer).Single(action =>
                entities.GetComponent<MetaDataComponent>(action).EntityPrototype?.ID == "MCActionModuleValiBoost");
            actions.PerformAction(wearer, boost, predicted: false);
        }

        async Task AssertClientEffect(bool active)
        {
            await client.WaitAssertion(() =>
            {
                var localWearer = client.EntMan.GetEntity(netWearer);
                Assert.That(client.EntMan.HasComponent<MCValiNecrosisEffectComponent>(localWearer), Is.EqualTo(active));
            });
        }
    }

    [Test]
    public async Task ValiGuideShowsReagentBonusesFromTheModulePrototype()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var client = pair.Client;
        var parser = client.ResolveDependency<DocumentParsingManager>();
        var culture = client.ResolveDependency<ILocalizationManager>().DefaultCulture;
        var prototypes = client.ResolveDependency<IPrototypeManager>();
        var components = client.ResolveDependency<IComponentFactory>();

        await client.WaitAssertion(() =>
        {
            var doc = new BoxContainer();
            var guideId = new ProtoId<GuideEntryPrototype>("MCGuideMarineValiReagents");
            Assert.That(parser.TryAddMarkup(doc, guideId), Is.True);
            var table = doc.Children.OfType<Document>().Single().Children.OfType<MCValiReagentTable>().Single();
            var module = prototypes.Index<EntityPrototype>("MCArmorModuleValiChemical");
            Assert.That(module.TryGetComponent<MCModuleValiComponent>(out var vali, components), Is.True);
            var entries = table.Children.Skip(1).Select(row => row.Children.OfType<BoxContainer>().Single()).ToArray();
            Assert.That(entries, Has.Length.EqualTo(vali!.ReagentBonuses.Count));
            Assert.That(entries.All(row => row.ChildCount == 7), Is.True);

            var values = entries.SelectMany(row => row.Children.OfType<Label>()).Select(cell => cell.Text).ToArray();
            Assert.That(values, Does.Contain(Loc.GetString("mc-module-vali-volume", ("amount", "5"))));
            Assert.That(values, Does.Contain(Loc.GetString("mc-module-vali-effect-percent",
                ("sign", "+"), ("amount", "10"))));
            Assert.That(values, Does.Contain(Loc.GetString("mc-module-vali-effect-percent",
                ("sign", "−"), ("amount", "20"))));
            Assert.That(values, Does.Contain(Loc.GetString("mc-module-vali-effect-units",
                ("sign", "−"), ("amount", 0.2d.ToString("0.##", culture)))));
            Assert.That(values, Does.Contain(Loc.GetString("mc-module-vali-effect-units",
                ("sign", "−"), ("amount", 0.3d.ToString("0.##", culture)))));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ValiShowsTheReserveAndOpensRadialSettings()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();
        var session = server.PlayerMan.GetSessionById(client.Session!.UserId);
        var previous = session.AttachedEntity;
        var entities = server.EntMan;
        var inventory = server.System<InventorySystem>();
        EntityUid wearer = default;
        EntityUid module = default;
        EntityUid harvester = default;
        NetEntity netWearer = default;

        await server.WaitAssertion(() =>
        {
            wearer = entities.SpawnEntity("MCMobHuman", map.GridCoords);
            var armor = entities.SpawnEntity("MCArmorModularJaegerInfantry", map.GridCoords);
            module = entities.SpawnEntity("MCValiRadialTestModule", map.GridCoords);
            harvester = entities.SpawnEntity("MCMeleeWeaponValiSword", map.GridCoords);
            server.PlayerMan.SetAttachedEntity(session, wearer);
            netWearer = entities.GetNetEntity(wearer);

            Assert.That(inventory.TryEquip(wearer, armor, "outerClothing", force: true), Is.True);
            Assert.That(server.System<MCArmorModuleSharedSystem>().TryAttachModuleToAnySlot(
                (armor, entities.GetComponent<MCArmorModularClothingComponent>(armor)),
                (module, entities.GetComponent<MCArmorModuleComponent>(module)), wearer), Is.True);
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(wearer, harvester), Is.True);
        });

        await pair.RunTicksSync(5);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.System<SharedUserInterfaceSystem>()
                .TryOpenUi(harvester, MCWeaponValiSelectReagentUi.Key, wearer), Is.True);
        });
        await pair.RunTicksSync(10);

        var ui = client.ResolveDependency<IUserInterfaceManager>();
        var overlays = client.ResolveDependency<IOverlayManager>();
        var sprites = client.System<SpriteSystem>();
        var popups = client.System<PopupSystem>();
        await OpenArmorSettingsFromHarvester();

        RadialMenuTextureButton tier = null!;
        await client.WaitAssertion(() =>
        {
            var buttons = GetRadialButtons();
            Assert.That(buttons, Has.Length.EqualTo(3));
            Assert.That(buttons.All(button => button.HasStyleClass("RadialMenuButton") &&
                button.Children.OfType<TextureRect>().Single().Texture is not null), Is.True);
            tier = buttons[0];

            var localWearer = client.EntMan.GetEntity(netWearer);
            Assert.That(overlays.HasOverlay<MCValiReserveOverlay>(), Is.True);
            var indicator = client.EntMan.GetComponent<MCValiWearerComponent>(localWearer);
            Assert.That(indicator.Fill, Is.EqualTo(0.5f));
            Assert.That(sprites.TryGetLayer(localWearer, "mc_vali_reserve", out _, false), Is.False);
        });

        await Click(tier);
        await pair.RunTicksSync(10);
        await client.WaitAssertion(() =>
        {
            var confirmation = Loc.GetString("mc-module-vali-setting-level", ("tier", 2), ("cost", 10));
            Assert.That(popups.WorldLabels.Any(label => label.Text == confirmation), Is.True);
        });

        await OpenArmorSettingsFromHarvester();

        RadialMenuTextureButton syncInjection = null!;
        await client.WaitAssertion(() =>
        {
            var tooltip = Loc.GetString("mc-module-vali-toggle-injection");
            syncInjection = GetRadialButtons().Single(button => button.ToolTip?.StartsWith(tooltip) == true);
            Assert.That(syncInjection.ToolTip, Does.Contain(Loc.GetString("mc-module-vali-injection-on")));
        });

        await Click(syncInjection);
        await pair.RunTicksSync(10);
        await server.WaitAssertion(() =>
        {
            var serverUi = server.System<SharedUserInterfaceSystem>();
            Assert.That(serverUi.TryGetUiState<MCValiUiState>(module, MCValiUi.Key, out var state), Is.True);
            Assert.That(state!.SyncInjectionWithBoost, Is.False);
            Assert.That(serverUi.IsUiOpen(harvester, MCWeaponValiSelectReagentUi.Key, wearer), Is.True);
        });

        await OpenArmorSettingsFromHarvester();
        await client.WaitAssertion(() =>
        {
            var tooltips = GetRadialButtons().Select(button => button.ToolTip);
            Assert.That(tooltips, Has.Some.Contains(Loc.GetString("mc-module-vali-injection-off")));
        });

        await server.WaitAssertion(() =>
        {
            Assert.That(inventory.TryUnequip(wearer, "outerClothing", force: true), Is.True);
        });
        await pair.RunTicksSync(5);
        await client.WaitAssertion(() =>
        {
            var localWearer = client.EntMan.GetEntity(netWearer);
            Assert.That(client.EntMan.HasComponent<MCValiWearerComponent>(localWearer), Is.False);
            Assert.That(ui.WindowRoot.Children.OfType<MCIconRadialMenu>().Single().Visible, Is.True);
        });

        RadialMenuTextureButton clearReagent = null!;
        await client.WaitAssertion(() =>
        {
            clearReagent = GetRadialButtons().Single();
            Assert.That(clearReagent.HasStyleClass("RadialMenuButton"), Is.True);
        });
        await Click(clearReagent);
        await pair.RunTicksSync(5);
        await client.WaitAssertion(() => Assert.That(ui.WindowRoot.Children.OfType<MCIconRadialMenu>(), Is.Empty));

        await server.WaitPost(() => server.PlayerMan.SetAttachedEntity(session, previous));
        await pair.CleanReturnAsync();

        async Task OpenArmorSettingsFromHarvester()
        {
            RadialMenuTextureButton gear = null!;
            await client.WaitAssertion(() =>
            {
                var tooltip = Loc.GetString("mc-module-vali-open-settings");
                gear = GetRadialButtons().Single(button => button.ToolTip == tooltip);
            });
            await Click(gear);
            await pair.RunTicksSync(10);
            await server.WaitAssertion(() =>
            {
                var serverUi = server.System<SharedUserInterfaceSystem>();
                Assert.That(serverUi.IsUiOpen(harvester, MCWeaponValiSelectReagentUi.Key, wearer), Is.True);
                Assert.That(serverUi.IsUiOpen(module, MCValiUi.Key, wearer), Is.True);
            });
        }

        RadialMenuTextureButton[] GetRadialButtons()
        {
            var radial = ui.WindowRoot.Children.OfType<MCIconRadialMenu>().Single(menu => menu.Visible);
            var size = new Vector2(320, 320);
            radial.Measure(size);
            radial.Arrange(UIBox2.FromDimensions(default, size));
            return radial.Children.OfType<RadialContainer>().Single().Children
                .OfType<RadialMenuTextureButton>().ToArray();
        }

        async Task Click(BaseButton button)
        {
            var center = new ScreenCoordinates(button.GlobalPixelPosition + button.PixelSize / 2, button.Window!.Id);
            foreach (var state in new[] { BoundKeyState.Down, BoundKeyState.Up })
            {
                await client.DoGuiEvent(button,
                    new GUIBoundKeyEventArgs(EngineKeyFunctions.UIClick, state, center, default, default, default));
            }
        }
    }
}
