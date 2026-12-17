using System.Linq;
using Content.Shared._MC.Xeno.Abilities.Defiler.Defile;
using Content.Shared._RMC14.Actions;
using Content.Shared.Actions;
using Content.Shared.Chemistry.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests;

[TestFixture]
public sealed class MCXenoDefileTest
{
    [Test]
    public async Task DefilePurgesOnlyMedicineAndToxins()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { NoLoadTestPrototypes = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var solutions = server.System<SharedSolutionContainerSystem>();
        var actions = server.System<SharedActionsSystem>();
        EntityUid target = default;

        await server.WaitAssertion(() =>
        {
            var defiler = server.EntMan.SpawnEntity("MCXenoDefiler", map.GridCoords);
            target = server.EntMan.SpawnEntity("MCMobHuman", map.GridCoords);
            Assert.That(solutions.TryGetSolution(target, "chemicals", out var solution), Is.True);
            foreach (var reagent in new[] { "MCWater", "MCParacetamol", "MCSleepToxin", "MCHemodile" })
            {
                Assert.That(solutions.TryAddReagent(solution!.Value, reagent, 5), Is.True);
            }

            var xenoActions = server.System<SharedRMCActionsSystem>();
            var action = xenoActions.GetActionsWithEvent<MCXenoDefileActionEvent>(defiler).Single();
            Assert.That(actions.SetEventTarget(action, target), Is.True);
            actions.PerformAction(defiler, action);
        });

        await pair.RunTicksSync(60);
        await server.WaitAssertion(() =>
        {
            Assert.That(solutions.TryGetSolution(target, "chemicals", out _, out var chemicals), Is.True);
            Assert.That(chemicals!.GetTotalPrototypeQuantity("MCParacetamol").Float(), Is.Zero);
            Assert.That(chemicals.GetTotalPrototypeQuantity("MCHemodile").Float(), Is.Zero);
            Assert.That(chemicals.GetTotalPrototypeQuantity("MCSleepToxin").Float(), Is.Zero);
            Assert.That(chemicals.GetTotalPrototypeQuantity("MCWater").Float(), Is.Positive);
        });

        await server.WaitPost(() => server.System<SharedMapSystem>().DeleteMap(map.MapId));
        await pair.CleanReturnAsync();
    }
}
