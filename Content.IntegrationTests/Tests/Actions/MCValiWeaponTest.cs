using System.Numerics;
using Content.Shared._MC.Weapon.Vali;
using Content.Shared._MC.Weapon.Vali.Components;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._RMC14.Weapons.Common;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Movement.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.Actions;

[TestFixture]
public sealed class MCValiWeaponTest
{
    [TestCase("MCBottleInaprovaline", "MCInaprovaline")]
    [TestCase("MCBottleDylovene", "MCDylovene")]
    [TestCase("MCBottleTramadol", "MCTramadol")]
    public async Task HarvesterPreparesConsumesAndRearmsOneDose(string bottlePrototype, string reagentId)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.EntMan;
        var hands = server.System<SharedHandsSystem>();
        var valiSystem = server.System<MCWeaponValiSystem>();
        var plasma = server.System<MCXenoPlasmaSystem>();
        var effects = server.System<SharedStatusEffectsSystem>();
        var map = await pair.CreateTestMap();
        var reagent = new ProtoId<ReagentPrototype>(reagentId);
        EntityUid user = default;
        EntityUid weapon = default;
        EntityUid target = default;
        float filled = 0;

        await server.WaitAssertion(() =>
        {
            user = entities.SpawnEntity("MCMobHuman", map.GridCoords);
            weapon = entities.SpawnEntity("MCMeleeWeaponValiSword", map.GridCoords);
            target = entities.SpawnEntity("MCXenoRunner", map.GridCoords.Offset(new Vector2(2, 0)));
            var bottle = entities.SpawnEntity(bottlePrototype, map.GridCoords);
            Assert.That(hands.TryPickupAnyHand(user, weapon), Is.True);
            Assert.That(hands.TryPickupAnyHand(user, bottle), Is.True);
            var fill = new InteractUsingEvent(user, bottle, weapon, map.GridCoords);
            entities.EventBus.RaiseLocalEvent(weapon, fill);
            Assert.That(fill.Handled, Is.True);
        });

        await server.WaitRunTicks(75);
        await server.WaitAssertion(() =>
        {
            var vali = entities.GetComponent<MCWeaponValiComponent>(weapon);
            filled = valiSystem.GetStoredReagentAmount((weapon, vali), reagent).Float();
            Assert.That(filled, Is.InRange(10, 30));
            Assert.That(vali.SelectedReagent, Is.EqualTo(reagent));
            Assert.That(vali.Reagent, Is.Null);

            var prime = new UniqueActionEvent(user);
            entities.EventBus.RaiseLocalEvent(weapon, prime);
            Assert.That(valiSystem.GetStoredReagentAmount((weapon, vali), reagent).Float(), Is.EqualTo(filled));
        });

        await server.WaitRunTicks(135);
        await server.WaitAssertion(() =>
        {
            var vali = entities.GetComponent<MCWeaponValiComponent>(weapon);
            Assert.That(vali.Reagent, Is.EqualTo(reagent));
            Assert.That(valiSystem.GetStoredReagentAmount((weapon, vali), reagent).Float(), Is.EqualTo(filled - 5));

            var melee = entities.GetComponent<MeleeWeaponComponent>(weapon);
            var before = plasma.GetPlasma(target);
            var movement = entities.GetComponent<MovementSpeedModifierComponent>(target);
            var sprintSpeed = movement.CurrentSprintSpeed;
            var hit = new MeleeHitEvent([target], user, weapon, melee.Damage, null);
            entities.EventBus.RaiseLocalEvent(weapon, hit);
            Assert.That(vali.Reagent, Is.Null);
            Assert.That(valiSystem.GetStoredReagentAmount((weapon, vali), reagent).Float(), Is.EqualTo(filled - 5));
            Assert.That(effects.TryGetStatusEffect(target, "MCStatusEffectValiMicrowaved", out _),
                Is.EqualTo(reagentId == "MCDylovene"));
            if (reagentId == "MCTramadol")
                Assert.That(movement.CurrentSprintSpeed, Is.LessThan(sprintSpeed));

            var expected = reagentId == "MCInaprovaline" ? before - 25 - 0.2f * plasma.GetMaxPlasma(target) : before;
            Assert.That(plasma.GetPlasma(target), Is.EqualTo(expected).Within(0.01f));
        });

        await server.WaitRunTicks(135);
        await server.WaitAssertion(() =>
        {
            var vali = entities.GetComponent<MCWeaponValiComponent>(weapon);
            Assert.That(vali.Reagent, Is.EqualTo(reagent));
            Assert.That(valiSystem.GetStoredReagentAmount((weapon, vali), reagent).Float(), Is.EqualTo(filled - 10));
        });
        await pair.CleanReturnAsync();
    }
}
