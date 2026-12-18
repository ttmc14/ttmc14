using System.Linq;
using System.Numerics;
using Content.Client.UserInterface.Systems.Chat;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Traits.Assorted;
using Robust.Client.UserInterface;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;

namespace Content.IntegrationTests._MC.Medical;

public sealed class MCDefibrillatorTest
{
    private const string Prototypes = """
        - type: entity
          parent: MCDefibrillator
          id: MCTestInstantDefibrillator
          components:
          - type: MCDefibrillator
            doAfterBase: 0
            doAfterUnskilledPenalty: 0
            doAfterSkillReduction: 0
        """;

    [Test]
    public async Task DefibrillatorReportsWhyTreatmentFailedAndRevivesAValidBody()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });
        await pair.LoadPrototypes([Prototypes]);
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var server = pair.Server;
        var entities = server.EntMan;
        var user = EntityUid.Invalid;
        var patient = EntityUid.Invalid;
        var first = EntityUid.Invalid;
        var second = EntityUid.Invalid;
        EntityUid? previous = null;
        var origin = map.GridCoords;
        await server.WaitAssertion(() =>
        {
            user = entities.SpawnAtPosition("MCMobHuman", origin);
            patient = entities.SpawnAtPosition("MCMobHuman", origin.Offset(Vector2.UnitX));
            first = entities.SpawnAtPosition("MCTestInstantDefibrillator", origin);
            second = entities.SpawnAtPosition("MCTestInstantDefibrillator", origin);
            var session = server.PlayerMan.Sessions.Single();
            previous = session.AttachedEntity;
            server.PlayerMan.SetAttachedEntity(session, user);
            var hands = server.System<SharedHandsSystem>();
            var toggle = server.System<ItemToggleSystem>();
            var states = server.System<MobStateSystem>();
            var thresholds = server.System<MobThresholdSystem>();
            var damageSystem = server.System<DamageableSystem>();
            var damageable = entities.GetComponent<DamageableComponent>(patient);
            Assert.That(hands.TryPickupAnyHand(user, first), Is.True);
            Assert.That(hands.TryPickupAnyHand(user, second), Is.True);
            Assert.That(toggle.TryActivate(first, user), Is.True);
            Assert.That(toggle.TryActivate(second, user), Is.True);
            Assert.That(thresholds.TryGetThresholdForState(patient, MobState.Dead, out var threshold), Is.True);
            Assert.That(threshold, Is.Not.Null);

            var damage = new DamageSpecifier
            {
                DamageDict = { ["MCBrute"] = threshold!.Value - FixedPoint2.New(1) },
            };
            damageSystem.SetDamage(patient, damageable, damage);
            states.ChangeMobState(patient, MobState.Dead);
            entities.AddComponent<UnrevivableComponent>(patient);
        });
        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            var states = server.System<MobStateSystem>();
            var damageable = entities.GetComponent<DamageableComponent>(patient);
            var before = damageable.TotalDamage;
            Zap(first);
            Assert.That(states.IsDead(patient), Is.True);
            Assert.That(damageable.TotalDamage, Is.EqualTo(before));

            entities.RemoveComponent<UnrevivableComponent>(patient);
            Zap(second);
            Assert.That(states.IsCritical(patient), Is.True);
        });
        await pair.RunTicksSync(10);

        var client = pair.Client;
        await client.WaitAssertion(() =>
        {
            var chat = client.ResolveDependency<IUserInterfaceManager>().GetUIController<ChatUIController>();
            var messages = chat.History.Where(entry => entry.Msg.Channel == ChatChannel.Local)
                .Select(entry => entry.Msg.Message).ToArray();
            Assert.That(messages, Does.Contain(Loc.GetString("defibrillator-unrevivable")));
            Assert.That(messages, Does.Contain(Loc.GetString("defibrillator-no-mind")));
        });
        await server.WaitPost(() => server.PlayerMan.SetAttachedEntity(server.PlayerMan.Sessions.Single(), previous));
        await pair.CleanReturnAsync();

        void Zap(EntityUid defibrillator)
        {
            var interact = new AfterInteractEvent(user, defibrillator, patient, origin.Offset(Vector2.UnitX), true);
            entities.EventBus.RaiseLocalEvent(defibrillator, interact);
            Assert.That(interact.Handled, Is.True);
        }
    }
}
