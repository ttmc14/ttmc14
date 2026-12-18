#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Shared._MC.Particles.Events;
using Content.Shared._MC.Xeno.Abilities.Defiler.ReagentSelector;
using Content.Shared._MC.Xeno.Abilities.Defiler.ReagentSlash;
using Content.Shared._MC.Xeno.Abilities.Panther.TearingTail;
using Content.Shared.Actions;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests._MC.Weapons.Range.Effects;

public sealed class MCReagentInjectionParticleTest
{
    [Test]
    public async Task AcidDimsInjectionActionsAndAnAcceptedDoseEmitsReagentColoredParticles()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });

        var (server, client) = pair;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var position = map.GridCoords.Offset(new Vector2(0.5f));
        var received = new List<MCParticleBurstEvent>();
        var expectedTint = Color.White;
        EntityUid? previous = null;

        void RecordBurst(object? sender, object message)
        {
            if (message is MCParticleBurstEvent { Burst.Effect.Id: "MCParticleReagentInjection" } burst)
                received.Add(burst);
        }

        await client.WaitPost(() => client.EntMan.EntityNetManager.ReceivedSystemMessage += RecordBurst);
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var session = server.PlayerMan.Sessions.Single();
            previous = session.AttachedEntity;
            server.PlayerMan.SetAttachedEntity(session, entities.SpawnAttachedTo("MobObserver", position));

            var panther = entities.SpawnAttachedTo("MCXenoPanther", position);
            var defiler = entities.SpawnAttachedTo("MCXenoDefiler", position);
            var target = entities.SpawnAttachedTo("MCMobHuman", position);
            var actions = server.System<SharedActionsSystem>();
            var selector = server.System<MCXenoReagentSelectorSystem>();
            var tail = actions.GetActions(panther).Single(action => actions.GetEvent(action) is MCXenoTearingTailActionEvent);
            var slash = actions.GetActions(defiler).Single(action => actions.GetEvent(action) is MCXenoReagentSlashActionEvent);

            selector.SetEntry(panther, "Acid");
            selector.SetEntry(defiler, "Acid");
            Assert.That(tail.Comp.Enabled && slash.Comp.Enabled, Is.True);
            Assert.That(tail.Comp.VisuallyDisabled && slash.Comp.VisuallyDisabled, Is.True);
            Assert.That(selector.TryInjectReagent(defiler, target, 5f), Is.False);

            selector.SetEntry(panther, "Neurotoxin");
            selector.SetEntry(defiler, "Neurotoxin");
            Assert.That(tail.Comp.VisuallyDisabled || slash.Comp.VisuallyDisabled, Is.False);
            Assert.That(selector.TryInjectReagent(defiler, target, 5f), Is.True);
            var solutions = server.System<SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetSolution(target, "chemicals", out _, out var contents), Is.True);
            Assert.That(contents!.GetTotalPrototypeQuantity("MCNeurotoxin"), Is.EqualTo(FixedPoint2.New(5)));
            var reagent = server.ProtoMan.Index(new ProtoId<ReagentPrototype>("MCNeurotoxin"));
            expectedTint = Color.InterpolateBetween(reagent.SubstanceColor, Color.White, 0.18f);
        });

        await pair.RunTicksSync(5);
        await client.WaitAssertion(() =>
        {
            Assert.That(received, Has.Count.EqualTo(1));
            Assert.That(received[0].Burst.Tint, Is.EqualTo(expectedTint));
        });

        await client.WaitPost(() => client.EntMan.EntityNetManager.ReceivedSystemMessage -= RecordBurst);
        await server.WaitPost(() =>
        {
            server.PlayerMan.SetAttachedEntity(server.PlayerMan.Sessions.Single(), previous);
            server.EntMan.DeleteEntity(map.MapUid);
        });
        await pair.CleanReturnAsync();
    }
}
