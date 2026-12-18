using System.Linq;
using Content.Client._MC.Roomba;
using Content.Server._MC.Roomba;
using Content.Shared._MC.AI;
using Content.Shared._MC.Roomba;
using Content.Shared._RMC14.Areas;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Doors.Components;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Containers;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

namespace Content.IntegrationTests._MC.Roomba;

public sealed class MCRoombaTest
{
    private static readonly string[] Ships = ["tgs_canterbury", "tgs_canterbury_mothership"];

    /// <summary>
    /// Verifies that both bridge layouts have room to deploy the vacuum.
    /// </summary>
    [TestCaseSource(nameof(Ships))]
    public async Task BridgeDeploysOneRobot(string ship)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            Dirty = true,
        });

        var server = pair.Server;
        var map = EntityUid.Invalid;
        var grid = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            map = server.System<SharedMapSystem>().CreateMap(out var id);
            var path = new ResPath($"/Maps/_MC/Shuttles/Canterbury/{ship}.yml");
            Assert.That(server.System<MapLoaderSystem>().TryLoadGrid(id, path, out var loaded), Is.True);
            grid = loaded.Value.Owner;
        });

        await pair.RunTicksSync(4);
        await server.WaitAssertion(() =>
        {
            var console = server.EntMan.EntityQuery<MCRoombaConsoleComponent, TransformComponent>()
                .Single(entry => entry.Item2.GridUid == grid).Item2;
            Assert.That(server.System<AreaSystem>().TryGetArea(console.Coordinates, out _, out var area), Is.True);
            Assert.That(area.ID, Is.EqualTo("MCAreaShipCanterburyCIC"));
            var count = server.EntMan.EntityQuery<MCRoombaComponent, TransformComponent>()
                .Count(entry => entry.Item2.GridUid == grid);
            Assert.That(count, Is.EqualTo(1));
            server.EntMan.DeleteEntity(map);
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Checks pickup, exclusion and return from a separate floor without a docking portal.
    /// </summary>
    [Test]
    public async Task ReturnsToSelectedShipAreaAndPreservesItems()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            Dirty = true,
        });

        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.EntMan;
        var maps = server.System<SharedMapSystem>();
        var transforms = server.System<SharedTransformSystem>();
        var containers = server.System<SharedContainerSystem>();
        var solutions = server.System<SharedSolutionContainerSystem>();
        var console = EntityUid.Invalid;
        var item = EntityUid.Invalid;
        var excluded = EntityUid.Invalid;
        var outside = EntityUid.Invalid;
        var robot = EntityUid.Invalid;
        var ground = EntityCoordinates.Invalid;

        await server.WaitPost(() =>
        {
            var ship = map.Grid;
            maps.SetTile(ship, ship.Comp, new Vector2i(1, 0), map.Tile.Tile);
            maps.SetTile(ship, ship.Comp, new Vector2i(2, 0), map.Tile.Tile);
            var areas = entities.EnsureComponent<AreaGridComponent>(ship);
            server.System<AreaSystem>().ReplaceArea(areas, new Vector2i(1, 0), "MCAreaShipCanterburyCIC");
            console = entities.SpawnAtPosition("MCRoombaConsole", new EntityCoordinates(ship, 0.5f, 0.5f));
            item = entities.SpawnAtPosition("MCBottleLemoline", new EntityCoordinates(ship, 1.5f, 0.5f));
            Assert.That(solutions.TryGetSolution(item, "drink", out var solution, out _), Is.True);
            Assert.That(solutions.RemoveReagent(solution.Value, "MCLemoline", 37), Is.True);
            excluded = entities.SpawnAtPosition("CMWrench", new EntityCoordinates(ship, 2.5f, 0.5f));
            var planet = maps.CreateGridEntity(map.MapId);
            // Leave a gap at (3, 0). The return route must turn on the planet before boarding.
            for (var x = 2; x <= 4; x++)
            {
                maps.SetTile(planet, new Vector2i(x, 1), map.Tile.Tile);
            }

            maps.SetTile(planet, planet.Comp, new Vector2i(4, 0), map.Tile.Tile);
            ground = new EntityCoordinates(planet, 4.5f, 0.5f);
            outside = entities.SpawnAtPosition("CMWrench", ground);
            var disable = new MCRoombaAreaMessage(string.Empty, false) { UiKey = MCRoombaUi.Key };
            entities.EventBus.RaiseLocalEvent(console, disable);
        });

        await pair.RunTicksSync(42);
        await server.WaitAssertion(() =>
        {
            robot = entities.AllEntities<MCRoombaComponent>()
                .Single(entry => entities.GetComponent<TransformComponent>(entry).GridUid == map.Grid.Owner).Owner;
            Assert.That(containers.GetContainer(console, "roomba-bin").Contains(item), Is.True);
            transforms.SetCoordinates(robot, ground);
        });

        for (var tick = 0; tick < 240; tick += 6)
        {
            await pair.RunTicksSync(6);
            await server.WaitAssertion(() =>
            {
                var position = entities.GetComponent<TransformComponent>(robot);
                Assert.That(position.GridUid, Is.Not.Null,
                    $"Left the floor at {position.Coordinates}, tick {tick + 6}");
            });
        }
        await server.WaitAssertion(() =>
        {
            var xform = entities.GetComponent<TransformComponent>(robot);
            Assert.That(xform.GridUid, Is.EqualTo(map.Grid.Owner), xform.Coordinates.ToString());
            Assert.That(xform.LocalPosition.Floored(), Is.EqualTo(new Vector2i(1, 0)));
            Assert.That(containers.IsEntityInContainer(excluded), Is.False);
            Assert.That(containers.IsEntityInContainer(outside), Is.False);
            // Change the patrol while the agent is running. Only the previously excluded tile remains reachable.
            var enable = new MCRoombaAreaMessage(string.Empty, true) { UiKey = MCRoombaUi.Key };
            var disable = new MCRoombaAreaMessage("MCAreaShipCanterburyCIC", false) { UiKey = MCRoombaUi.Key };
            entities.EventBus.RaiseLocalEvent(console, enable);
            entities.EventBus.RaiseLocalEvent(console, disable);
        });

        await pair.RunTicksSync(120);
        await server.WaitAssertion(() =>
        {
            var position = entities.GetComponent<TransformComponent>(robot);
            Assert.That(position.GridUid, Is.EqualTo(map.Grid.Owner));
            Assert.That(position.LocalPosition.Floored(), Is.EqualTo(new Vector2i(2, 0)));
            Assert.That(containers.GetContainer(console, "roomba-bin").Contains(excluded), Is.True);
            Assert.That(containers.IsEntityInContainer(outside), Is.False);
            entities.DeleteEntity(robot);
            var bin = containers.GetContainer(console, "roomba-bin");
            Assert.That(bin.Contains(item), Is.True);
            var retrieve = new MCRoombaRetrieveMessage(entities.GetNetEntity(item))
            {
                Actor = console,
                UiKey = MCRoombaUi.Key,
            };
            entities.EventBus.RaiseLocalEvent(console, retrieve);
            Assert.That(bin.Contains(item), Is.False);
            // A second client may still have the old listing after the first retrieval.
            entities.EventBus.RaiseLocalEvent(console, retrieve);
            Assert.That(entities.EntityExists(item), Is.True);
            Assert.That(containers.IsEntityInContainer(item), Is.False);
            Assert.That(solutions.TryGetSolution(item, "drink", out _, out var solution), Is.True);
            Assert.That(solution.GetTotalPrototypeQuantity("MCLemoline").Float(), Is.EqualTo(203f));
            var bottles = entities.EntityQuery<MetaDataComponent, TransformComponent>()
                .Count(entry => entry.Item2.MapUid == map.MapUid &&
                                entry.Item1.EntityPrototype?.ID == "MCBottleLemoline");
            Assert.That(bottles, Is.EqualTo(1));
        });

        await server.WaitPost(() => entities.DeleteEntity(map.MapUid));
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Checks the idle timer, then forces the vacuum to skip an isolated item and pursue a reachable one.
    /// </summary>
    [Test]
    public async Task PursuesStationaryItemsWithoutOpeningBarricades()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Map = "MCTalos", Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var maps = server.System<SharedMapSystem>();
        var containers = server.System<SharedContainerSystem>();
        var console = EntityUid.Invalid;
        var reachable = EntityUid.Invalid;
        var blocked = EntityUid.Invalid;
        var barricade = EntityUid.Invalid;
        Entity<MCAIAgentComponent> robot = default;
        MCAISensorRoombaItems sensor = null;

        await server.WaitPost(() =>
        {
            for (var x = 1; x <= 6; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            for (var x = 1; x <= 2; x++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, 1), map.Tile.Tile);
                maps.SetTile(map.Grid, new Vector2i(x, 2), map.Tile.Tile);
            }

            var areas = entities.EnsureComponent<AreaGridComponent>(map.Grid);
            server.System<AreaSystem>().ReplaceArea(areas, new Vector2i(1, 0), "MCAreaShipCanterburyCIC");
            console = entities.SpawnAtPosition("MCRoombaConsole", At(0, 0));
            entities.SpawnAtPosition("MCWindowDirectional", At(1, 1));
            barricade = entities.SpawnAtPosition("MCBarricadeMetalFolding", At(2, 1));
            blocked = entities.SpawnAtPosition("CMWrench", At(1, 2));
            reachable = entities.SpawnAtPosition("CMWrench", At(5, 0));
            EnableUnmarked(false);
        });

        await pair.RunTicksSync(5 * server.Timing.TickRate);
        await server.WaitAssertion(() =>
        {
            var uid = entities.AllEntities<MCRoombaComponent>()
                .Single(entry => entities.GetComponent<TransformComponent>(entry).GridUid == map.Grid.Owner).Owner;
            robot = (uid, entities.GetComponent<MCAIAgentComponent>(uid));
            sensor = robot.Comp.Sensors.OfType<MCAISensorRoombaItems>().Single();
            EnableUnmarked(true);
            sensor.RaiseUpdate(entities, robot);
            Assert.That(robot.Comp.Memory.ContainerTryGet<EntityUid>(sensor.TargetKey, out _), Is.False);
            EnableUnmarked(false);
            server.System<SharedTransformSystem>().SetCoordinates(blocked, At(2, 2));
        });

        await pair.RunTicksSync(3 * server.Timing.TickRate);
        await server.WaitAssertion(() =>
        {
            EnableUnmarked(true);
            AssertTarget(reachable);
            EnableUnmarked(false);
        });

        await pair.RunTicksSync(5 * server.Timing.TickRate);
        await server.WaitAssertion(() =>
        {
            EnableUnmarked(true);
            AssertTarget(blocked);
        });

        await pair.RunTicksSync(5 * server.Timing.TickRate);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<DoorComponent>(barricade).State, Is.EqualTo(DoorState.Closed));
            Assert.That(containers.IsEntityInContainer(blocked), Is.False);
            Assert.That(containers.GetContainer(console, "roomba-bin").Contains(reachable), Is.True);
            entities.DeleteEntity(map.MapUid);
        });
        await pair.CleanReturnAsync();

        EntityCoordinates At(int x, int y) => new(map.Grid, x + 0.5f, y + 0.5f);

        void EnableUnmarked(bool enabled)
        {
            var message = new MCRoombaAreaMessage(string.Empty, enabled) { UiKey = MCRoombaUi.Key };
            entities.EventBus.RaiseLocalEvent(console, message);
        }

        void AssertTarget(EntityUid expected)
        {
            sensor.RaiseUpdate(entities, robot);
            Assert.That(robot.Comp.Memory.ContainerTryGet<EntityUid>(sensor.TargetKey, out var target), Is.True);
            Assert.That(target, Is.EqualTo(expected));
        }
    }

    /// <summary>
    /// Keeps identical items distinct and retains the search when the server removes one of them.
    /// </summary>
    [Test]
    public async Task ConsolePreservesItemIdentityAndSearch()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Map = "MCTalos" });
        await pair.Client.WaitAssertion(() =>
        {
            var window = new MCRoombaWindow();
            window.OpenCentered();
            var first = new NetEntity(100);
            var second = new NetEntity(101);
            var state = new MCRoombaState(new() { [first] = "Wrench", [second] = "Wrench" },
                new() { [string.Empty] = true, ["MCAreaShipCanterburyCIC"] = false }, true);
            window.UpdateState(state);
            var rows = window.FindControl<BoxContainer>("Items");
            var areas = window.FindControl<BoxContainer>("Areas");
            var search = window.FindControl<LineEdit>("Search");
            var empty = window.FindControl<Label>("Empty");
            Assert.That(areas.ChildCount, Is.EqualTo(2));
            Assert.That(rows.ChildCount, Is.EqualTo(2));
            Assert.That(rows.GetChild(0).FindControl<SpriteView>("Icon").NetEnt, Is.EqualTo(first));
            Assert.That(rows.GetChild(1).FindControl<SpriteView>("Icon").NetEnt, Is.EqualTo(second));
            search.Text = "bottle";
            state.Items.Remove(first);
            window.UpdateState(state);
            Assert.That(search.Text, Is.EqualTo("bottle"));
            Assert.That(empty.Visible, Is.True);
            Assert.That(rows.ChildCount, Is.EqualTo(1));
            Assert.That(rows.GetChild(0).FindControl<SpriteView>("Icon").NetEnt, Is.EqualTo(second));
            search.Text = "wre";
            window.UpdateState(state);
            Assert.That(empty.Visible, Is.False);
            Assert.That(rows.GetChild(0).Visible, Is.True);
            window.Close();
        });
        await pair.CleanReturnAsync();
    }
}
