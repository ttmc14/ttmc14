using Content.Server._MC.AI;
using Content.Server._MC.AI.Actions;
using Content.Shared._MC.AI;
using Content.Shared._RMC14.Areas;
using Content.Shared.Movement.Components;
using Content.Shared.NPC;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests._MC.AI;

public sealed class MCAIFloorNavigationTest
{
    /// <summary>
    /// Drives a non-vacuum agent through the ordinary MCAI movement action.
    /// </summary>
    [Test]
    public async Task MoveToTargetRespectsExcludedTilesAndCrossesUndockedGrids()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Map = "MCTalos", Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var maps = server.System<SharedMapSystem>();
        var entities = server.EntMan;
        var navigation = server.System<MCAIFloorNavigationSystem>();
        var action = new MCAIActionMoveToTarget { ArriveOnTile = true, TargetKey = "test-site" };
        Entity<MCAIAgentComponent> agent = default;
        var target = new EntityCoordinates(map.Grid, 2.5f, 0.5f);
        var landing = EntityCoordinates.Invalid;
        var forbidden = new Vector2i(1, 0);
        await server.WaitPost(() =>
        {
            for (var x = 0; x < 3; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
                maps.SetTile(map.Grid, new Vector2i(x, 1), map.Tile.Tile);
            }

            var areas = entities.EnsureComponent<AreaGridComponent>(map.Grid);
            server.System<AreaSystem>().ReplaceArea(areas, forbidden, "MCAreaShipCanterburyMedical");
            var shuttle = maps.CreateGridEntity(map.MapId);
            maps.SetTile(shuttle, new Vector2i(3, 1), map.Tile.Tile);
            maps.SetTile(shuttle, new Vector2i(4, 1), map.Tile.Tile);
            landing = new EntityCoordinates(shuttle, 4.5f, 1.5f);

            var uid = entities.SpawnAtPosition("MCXenoDefender", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            entities.EnsureComponent<InputMoverComponent>(uid);
            agent = (uid, entities.EnsureComponent<MCAIAgentComponent>(uid));
            entities.EnsureComponent<ActiveNPCComponent>(uid);
            navigation.SetTerritory(uid, map.Grid, ["MCAreaShipCanterburyMedical"], false);
            agent.Comp.Memory.ContainerSet(action.TargetKey, target);
        });

        await Reach(target);
        await server.WaitAssertion(() =>
        {
            agent.Comp.Memory.ContainerSet(action.TargetKey, landing);
            Assert.That(action.RaiseUpdate(entities, agent, 0f), Is.EqualTo(MCAIActionStatus.Failed));
            action.RaiseShutdown(entities, agent);
            entities.RemoveComponent<MCAITerritoryComponent>(agent);
        });
        await Reach(landing);

        await server.WaitPost(() => entities.DeleteEntity(map.MapUid));
        await pair.CleanReturnAsync();

        async Task Reach(EntityCoordinates goal)
        {
            var status = MCAIActionStatus.Running;
            for (var i = 0; i < 120 && status == MCAIActionStatus.Running; i++)
            {
                await server.WaitAssertion(() =>
                {
                    var xform = entities.GetComponent<TransformComponent>(agent);
                    if (xform.GridUid == map.Grid.Owner)
                    {
                        Assert.That(xform.LocalPosition.Floored(), Is.Not.EqualTo(forbidden));
                    }

                    status = action.RaiseUpdate(entities, agent, 0.05f);
                });
                await pair.RunTicksSync(3);
            }

            await server.WaitAssertion(() =>
            {
                var xform = entities.GetComponent<TransformComponent>(agent);
                Assert.That(status, Is.EqualTo(MCAIActionStatus.Finished), $"Stopped at {xform.Coordinates}");
                Assert.That(xform.GridUid, Is.EqualTo(goal.EntityId));
                Assert.That(xform.LocalPosition.Floored(), Is.EqualTo(goal.Position.Floored()));
                action.RaiseShutdown(entities, agent);
            });
        }
    }
}
