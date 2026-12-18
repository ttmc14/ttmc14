using System.Linq;
using System.Numerics;
using Content.Client.Gameplay;
using Content.Client.UserInterface.Controls;
using Content.Shared._MC.StatusEffects.Stun;
using Content.Shared._MC.Xeno.Abilities.King.Conqueror;
using Content.Shared._MC.Xeno.Constructions.ResinTrap;
using Content.Shared._MC.Xeno.Evolution.Primordial;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._RMC14.Xenonids.Weeds;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Damage;
using Content.Shared.Interaction;
using Content.Shared.StepTrigger.Systems;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee.Events;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;

namespace Content.IntegrationTests._MC.Xeno;

[TestFixture]
public sealed class MCXenoPrimordialTest
{
    [Test]
    public async Task PrimordialActionsFollowTierAndHiveMembership()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { NoLoadTestPrototypes = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var hives = server.System<MCSharedXenoHiveSystem>();
        var primordial = server.System<MCXenoPrimordialSystem>();
        var actions = server.System<SharedActionsSystem>();

        await server.WaitAssertion(() =>
        {
            var hive = entities.SpawnEntity("MCXenoHive", map.GridCoords);
            var otherHive = entities.SpawnEntity("MCXenoHive", map.GridCoords);
            var dancer = entities.SpawnEntity("MCXenoPraetorianDancer", map.GridCoords);
            var foreignDancer = entities.SpawnEntity("MCXenoPraetorianDancer", map.GridCoords);
            var globadier = entities.SpawnEntity("MCXenoSpitterGlobadier", map.GridCoords);
            hives.SetHive(dancer, hive);
            hives.SetHive(foreignDancer, otherHive);
            hives.SetHive(globadier, hive);

            Assert.That(Count(dancer, "MCActionXenoBuildResinTrap"), Is.EqualTo(1));
            Assert.That(Count(dancer, "MCActionXenoDancerBatonPass"), Is.Zero);
            Assert.That(primordial.TryUnlock(hive, 3), Is.True);
            Assert.That(primordial.TryUnlock(hive, 3), Is.False);
            Assert.That(Count(dancer, "MCActionXenoDancerBatonPass"), Is.EqualTo(1));
            Assert.That(Count(dancer, "MCActionXenoDancerAcidDash"), Is.EqualTo(1));
            Assert.That(Count(foreignDancer, "MCActionXenoDancerBatonPass"), Is.Zero);
            Assert.That(Count(globadier, "MCActionXenoGlobadierAcidRocket"), Is.Zero);

            var sizzler = entities.SpawnEntity("MCXenoBoilerSizzler", map.GridCoords);
            hives.SetHive(sizzler, hive);
            Assert.That(Count(sizzler, "MCActionXenoSizzlerHighPressureSpit"), Is.EqualTo(1));

            hives.SetHive(dancer, otherHive);
            Assert.That(Count(dancer, "MCActionXenoDancerBatonPass"), Is.Zero);
            Assert.That(Count(dancer, "MCActionXenoBuildResinTrap"), Is.EqualTo(1));

            int Count(EntityUid uid, string id)
            {
                return actions.GetActions(uid).Count(action =>
                    entities.GetComponent<MetaDataComponent>(action.Owner).EntityPrototype?.ID == id);
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DancerTrapCanBeChargedAgainAfterAHostileStep()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { NoLoadTestPrototypes = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var hives = server.System<MCSharedXenoHiveSystem>();
        var appearance = server.System<SharedAppearanceSystem>();
        var stun = server.System<MCStunSystem>();
        EntityUid dancer = default;
        EntityUid trap = default;
        EntityUid marine = default;

        await server.WaitAssertion(() =>
        {
            var hive = entities.SpawnAtPosition("MCXenoHive", map.GridCoords);
            dancer = entities.SpawnAtPosition("MCXenoPraetorianDancer", map.GridCoords);
            trap = entities.SpawnAtPosition("MCXenoResinTrap", map.GridCoords);
            marine = entities.SpawnAtPosition("MCMobHuman", new EntityCoordinates(map.Grid, 1.5f, 0.5f));
            hives.SetHive(dancer, hive);
            hives.SetHive(trap, hive);
            BeginFilling();
        });

        await server.WaitRunTicks(70);
        await server.WaitAssertion(() =>
        {
            AssertCharge(MCXenoResinTrapCharge.StrongAcid);
            var friendlyStep = new StepTriggeredOnEvent(trap, dancer);
            entities.EventBus.RaiseLocalEvent(trap, ref friendlyStep);
            AssertCharge(MCXenoResinTrapCharge.StrongAcid);

            var hostileStep = new StepTriggeredOnEvent(trap, marine);
            entities.EventBus.RaiseLocalEvent(trap, ref hostileStep);
            AssertCharge(MCXenoResinTrapCharge.Empty);
            Assert.That(stun.IsParalyzed(marine), Is.True);
            BeginFilling();
        });

        await server.WaitRunTicks(70);
        await server.WaitAssertion(() => AssertCharge(MCXenoResinTrapCharge.StrongAcid));
        await pair.CleanReturnAsync();

        void BeginFilling()
        {
            var interact = new InteractHandEvent(dancer, trap);
            entities.EventBus.RaiseLocalEvent(trap, interact);
            Assert.That(interact.Handled, Is.True);
        }

        void AssertCharge(MCXenoResinTrapCharge expected)
        {
            Assert.That(appearance.TryGetData<MCXenoResinTrapCharge>(trap, MCXenoResinTrapVisuals.Charge, out var charge),
                Is.True);
            Assert.That(charge, Is.EqualTo(expected));
        }
    }

    [Test]
    public async Task ObliterationStopsOnlyPassivePlasmaRegeneration()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { NoLoadTestPrototypes = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var hives = server.System<MCSharedXenoHiveSystem>();
        var primordial = server.System<MCXenoPrimordialSystem>();
        var plasma = server.System<MCXenoPlasmaSystem>();
        var actions = server.System<SharedActionsSystem>();
        var weeds = server.System<SharedXenoWeedsSystem>();
        var position = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
        const int normalCap = 525;
        const int afterCharge = 450;
        EntityUid hive = default;
        EntityUid king = default;
        Entity<ActionComponent> obliteration = default;

        await server.WaitAssertion(() =>
        {
            hive = entities.SpawnAtPosition("MCXenoHive", position);
            king = entities.SpawnAtPosition("MCXenoKingConqueror", position);
            hives.SetHive(king, hive);
            Assert.That(primordial.TryUnlock(hive, 4), Is.True);
            obliteration = actions.GetActions(king).Single(action =>
                entities.GetComponent<MetaDataComponent>(action.Owner).EntityPrototype?.ID ==
                "MCActionXenoConquerorObliteration");

            plasma.SetPassiveRegenLimit(king, normalCap);
            Assert.That(weeds.IsOnFriendlyWeeds(king), Is.False);
            actions.PerformAction(king, obliteration, predicted: false);
            Assert.That(plasma.GetPlasma(king), Is.EqualTo(afterCharge));
        });

        await server.WaitRunTicks(55);
        await server.WaitAssertion(() =>
        {
            Assert.That(plasma.GetPlasma(king), Is.EqualTo(afterCharge));
            plasma.RegenPlasma(king, 10);
            Assert.That(plasma.GetPlasma(king), Is.EqualTo(afterCharge + 10));

            var tileWeeds = entities.SpawnAtPosition("MCXenoWeeds", position);
            hives.SetHive(tileWeeds, hive);
            weeds.UpdateQueued(king);
            Assert.That(weeds.IsOnFriendlyWeeds(king), Is.True);
        });

        await server.WaitRunTicks(55);
        await server.WaitAssertion(() =>
        {
            Assert.That(plasma.GetPlasma(king), Is.EqualTo(afterCharge + 10));
            actions.PerformAction(king, obliteration, predicted: false);
            Assert.That(plasma.GetWeedRegenLimit(king), Is.EqualTo(normalCap));
        });

        await server.WaitRunTicks(55);
        await server.WaitAssertion(() =>
        {
            Assert.That(plasma.GetPlasma(king), Is.EqualTo(normalCap));
            actions.PerformAction(king, obliteration, predicted: false);
            Assert.That(plasma.GetWeedRegenLimit(king), Is.Zero);
            var otherHive = entities.SpawnAtPosition("MCXenoHive", position);
            hives.SetHive(king, otherHive);
        });

        await server.WaitRunTicks(2);
        await server.WaitAssertion(() => Assert.That(plasma.GetWeedRegenLimit(king), Is.EqualTo(normalCap)));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ConquerorComboHudShowsHitsAndTheRefreshedWindow()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            NoLoadTestPrototypes = true,
        });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var actions = server.System<SharedActionsSystem>();
        var ui = client.ResolveDependency<IUserInterfaceManager>();
        var strikeDamage = new DamageSpecifier { DamageDict = { ["MCBrute"] = 50 } };
        EntityUid? previous = null;
        EntityUid king = default;
        EntityUid target = default;

        await server.WaitAssertion(() =>
        {
            king = entities.SpawnAtPosition("MCXenoKingConqueror", map.GridCoords);
            target = entities.SpawnAtPosition("MCMobHuman", new EntityCoordinates(map.Grid, 1.5f, 0.5f));
            var session = server.PlayerMan.Sessions.Single();
            previous = session.AttachedEntity;
            server.PlayerMan.SetAttachedEntity(session, king);
            var will = actions.GetActions(king).Single(action =>
                entities.GetComponent<MetaDataComponent>(action.Owner).EntityPrototype?.ID == "MCActionXenoConquerorWill");
            actions.PerformAction(king, will, predicted: false);
        });
        await pair.RunTicksSync(12);
        var state = client.ResolveDependency<IStateManager>();
        await client.WaitPost(() => state.RequestStateChange<GameplayState>());
        await pair.RunTicksSync(4);
        await client.WaitAssertion(() => Assert.That(GetHud().Visible, Is.False));

        await server.WaitAssertion(() => Hit(right: false));
        await pair.RunTicksSync(12);
        await client.WaitAssertion(() => CheckHud("L", 5f, 6f));

        await pair.RunSeconds(4.1f);
        await client.WaitAssertion(() => CheckHud("L", 0f, 2f));

        await server.WaitAssertion(() => Hit(right: true));
        await pair.RunTicksSync(12);
        await client.WaitAssertion(() => CheckHud("LR", 5f, 6f));

        await pair.RunSeconds(6.1f);
        await client.WaitAssertion(() => Assert.That(GetHud().Visible, Is.False));

        await server.WaitAssertion(() =>
        {
            Hit(right: false);
            Hit(right: true);
            Hit(right: false);
        });
        await pair.RunTicksSync(12);
        await client.WaitAssertion(() => CheckHud("LRL", 6f, 6f));

        await pair.RunSeconds(2.1f);
        await client.WaitAssertion(() => Assert.That(GetHud().Visible, Is.False));
        await server.WaitAssertion(() =>
            server.PlayerMan.SetAttachedEntity(server.PlayerMan.Sessions.Single(), previous));
        await pair.RunTicksSync(12);
        await pair.CleanReturnAsync();

        void Hit(bool right)
        {
            var hit = new MeleeHitEvent([target], king, king, strikeDamage, right ? Vector2.UnitX : null);
            entities.EventBus.RaiseLocalEvent(king, hit);
        }

        Control GetHud()
        {
            var viewport = ui.GetActiveUIWidgetOrNull<MainViewport>();
            Assert.That(viewport, Is.Not.Null);
            return viewport!.Children.Single(control => control.Name == "ConquerorComboHud");
        }

        void CheckHud(string sequence, float minTime, float maxTime)
        {
            var hud = GetHud();
            Assert.That(hud.Visible, Is.True);
            var content = hud.Children.Single();
            var hits = content.Children.OfType<BoxContainer>().Last().Children
                .Select(slot => ((Label) slot.Children.Single()).Text);
            var expectedHits = sequence.PadRight(MCXenoConquerorSystem.ComboLength).Select(hit => hit switch
            {
                'L' => Loc.GetString("mc-conqueror-hud-light"),
                'R' => Loc.GetString("mc-conqueror-hud-heavy"),
                _ => "—",
            });
            Assert.That(hits, Is.EqualTo(expectedHits));
            Assert.That(content.Children.OfType<ProgressBar>().Single().Value, Is.InRange(minTime, maxTime));
        }
    }

    [Test]
    public async Task ConquerorResolvesAllFourFinishers()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { NoLoadTestPrototypes = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var actions = server.System<SharedActionsSystem>();

        await server.WaitAssertion(() =>
        {
            CheckFinisher(false, false);
            CheckFinisher(false, true);
            CheckFinisher(true, false);
            CheckFinisher(true, true);
        });

        await pair.CleanReturnAsync();

        void CheckFinisher(bool secondRight, bool thirdRight)
        {
            var king = entities.SpawnAtPosition("MCXenoKingConqueror", map.GridCoords);
            var target = entities.SpawnAtPosition("MCMobHuman", new EntityCoordinates(map.Grid, 1.5f, 0.5f));
            var will = actions.GetActions(king).Single(action =>
                entities.GetComponent<MetaDataComponent>(action.Owner).EntityPrototype?.ID == "MCActionXenoConquerorWill");
            actions.PerformAction(king, will, predicted: false);
            var damage = new DamageSpecifier { DamageDict = { ["MCBrute"] = 50 } };

            Hit(false);
            Hit(secondRight);
            Assert.That(entities.GetComponent<DamageableComponent>(target).TotalDamage.Float(), Is.Zero);
            Assert.That(entities.HasComponent<SlowedDownComponent>(target), Is.False);
            Assert.That(entities.HasComponent<MCXenoConquerorKickedComponent>(target), Is.False);

            Hit(thirdRight);
            if (secondRight && thirdRight)
                Assert.That(entities.HasComponent<MCXenoConquerorKickedComponent>(target), Is.True);
            else if (secondRight || thirdRight)
                Assert.That(entities.HasComponent<SlowedDownComponent>(target), Is.True);
            else
                Assert.That(entities.GetComponent<DamageableComponent>(target).TotalDamage.Float(), Is.EqualTo(10f));

            void Hit(bool right)
            {
                var hit = new MeleeHitEvent([target], king, king, damage, right ? Vector2.UnitX : null);
                entities.EventBus.RaiseLocalEvent(king, hit);
            }
        }
    }
}
