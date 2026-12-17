using System.Numerics;
using Content.Server.Doors.Systems;
using Content.Shared.Doors.Components;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests._MC.Lighting;

public sealed class MCWallLightTest
{
    /// <summary>
    /// Checks light paths through the two-tile bunk entrance on the Pillar of Spring.
    /// Solid leaves also verify that a closed door still blocks light.
    /// </summary>
    [Test]
    public async Task LightReachesTheCorridorThroughAnOpenDoubleDoor()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });

        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var maps = server.System<SharedMapSystem>();
        var doors = server.System<DoorSystem>();
        var occluders = server.System<OccluderSystem>();
        var corridor = new MapCoordinates(0.75f, 2f, map.MapId);
        EntityUid upper = default;
        EntityUid lower = default;
        MapCoordinates source = default;

        await server.WaitAssertion(() =>
        {
            for (var x = 0; x < 3; x++)
            {
                for (var y = 0; y < 4; y++)
                {
                    maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
                }
            }

            entities.SpawnAttachedTo("CMWallReinforcedAlmayer", new EntityCoordinates(map.Grid, 1.5f, 0.5f));
            entities.SpawnAttachedTo("CMWallReinforcedAlmayer", new EntityCoordinates(map.Grid, 1.5f, 3.5f));
            lower = entities.SpawnAttachedTo(
                "MCDoubleDoorShipSolid",
                new EntityCoordinates(map.Grid, 1.5f, 1.5f),
                rotation: Direction.North.ToAngle());
            upper = entities.SpawnAttachedTo("MCDoubleDoorShipSolid", new EntityCoordinates(map.Grid, 1.5f, 2.5f));

            var fixture = server.ProtoMan.Index(new EntProtoId("MCLightFixture"));
            var factory = server.ResolveDependency<IComponentFactory>();
            Assert.That(fixture.TryComp<PointLightComponent>(out var light, factory), Is.True);
            var offset = Direction.West.ToAngle().RotateVec(light.Offset);
            source = new MapCoordinates(new Vector2(2.5f, 0.5f) + offset, map.MapId);
        });

        await pair.RunTicksSync(2);
        await server.WaitAssertion(() =>
        {
            Assert.That(occluders.InRangeUnoccluded(source, corridor, 10f, ignoreTouching: false), Is.False);
            doors.StartOpening(upper);
        });

        await pair.RunSeconds(1f);
        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<DoorComponent>(upper).State, Is.EqualTo(DoorState.Open));
            Assert.That(entities.GetComponent<DoorComponent>(lower).State, Is.EqualTo(DoorState.Open));
            Assert.That(occluders.InRangeUnoccluded(source, corridor, 10f, ignoreTouching: false), Is.True);
        });

        await server.WaitPost(() => entities.DeleteEntity(map.MapUid));
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Checks that a wall on the adjacent tile cannot occlude the source of a mounted light.
    /// </summary>
    [Test]
    public async Task WallLightsStayInsideTheRoomTile()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });

        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var factory = server.ResolveDependency<IComponentFactory>();
            EntProtoId[] fixtures =
            [
                "MCLightFixture",
                "MCLightFixtureSmall",
                "MCLightFixtureAlwaysPowered",
                "MCLightFixtureRedAlwaysPowered",
                "RMCLightFixtureDoubleAlwaysPowered",
                "RMCLightFixtureSmallBlue",
            ];

            foreach (var id in fixtures)
            {
                var prototype = server.ProtoMan.Index(id);
                var hasLight = prototype.TryComp<PointLightComponent>(out var light, factory);
                Assert.That(hasLight, Is.True, id.Id);
                Assert.That(float.Abs(light.Offset.X), Is.LessThan(0.5f), id.Id);
                Assert.That(float.Abs(light.Offset.Y), Is.LessThan(0.5f), id.Id);
            }
        });

        await pair.CleanReturnAsync();
    }
}
