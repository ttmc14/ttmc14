using System.Numerics;
using Content.Server.Gravity;
using Content.Shared._MC.Vehicle.Operated;
using Content.Shared._MC.Vehicle.Ridden;
using Content.Shared._MC.Vehicle.Ridden.Components;
using Content.Shared.Buckle;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Explosion.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Gravity;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Movement.Systems;
using Robust.Client.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;

namespace Content.IntegrationTests._MC.Vehicle;

public sealed class MCVehicleMotorbikeTest
{
    /// <summary>
    /// Checks that interpolating a turn between ticks keeps both riders on their seats.
    /// </summary>
    [Test]
    public async Task ClientInterpolationKeepsBothMotorbikeRidersSeated()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });
        var (server, client) = pair;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var bike = EntityUid.Invalid;
        var driver = EntityUid.Invalid;
        var passenger = EntityUid.Invalid;
        var seat = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            var origin = map.GridCoords.Offset(new Vector2(0.5f));
            bike = server.EntMan.SpawnAtPosition("MCVehicleRiddenMotorbike", origin);
            driver = server.EntMan.SpawnAtPosition("MCMobHuman", origin.Offset(-Vector2.UnitX * 0.85f));
            var part = server.EntMan.SpawnAtPosition("MCVehicleMotorbikeSidecar", origin);
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(driver, part), Is.True);
            var interaction = new InteractUsingEvent(driver, part, bike, origin);
            server.EntMan.EventBus.RaiseLocalEvent(bike, interaction, true);
        });
        await pair.RunTicksSync(3 * server.Timing.TickRate + 2);
        await server.WaitAssertion(() =>
        {
            seat = server.System<MCVehicleSidecarSystem>().GetSeat(bike)!.Value;
            var origin = server.EntMan.GetComponent<TransformComponent>(bike).Coordinates;
            passenger = server.EntMan.SpawnAtPosition("MCMobHuman", origin.Offset(Vector2.UnitX));
            var buckle = server.System<SharedBuckleSystem>();
            Assert.That(buckle.TryBuckle(driver, driver, bike), Is.True);
            Assert.That(buckle.TryBuckle(passenger, passenger, seat), Is.True);
        });
        await pair.RunTicksSync(8);
        await client.WaitAssertion(() =>
        {
            var transforms = client.System<SharedTransformSystem>();
            var buckle = client.System<SharedBuckleSystem>();
            var motorbike = pair.ToClientUid(bike);
            var sidecar = pair.ToClientUid(seat);
            var seatTransform = client.EntMan.GetComponent<TransformComponent>(sidecar);
            var rider = pair.ToClientUid(driver);
            var occupant = pair.ToClientUid(passenger);
            var riderTransform = client.EntMan.GetComponent<TransformComponent>(rider);
            var occupantTransform = client.EntMan.GetComponent<TransformComponent>(occupant);
            Assert.That(riderTransform.ParentUid, Is.EqualTo(motorbike));
            Assert.That(occupantTransform.ParentUid, Is.EqualTo(sidecar));
            var timing = client.Timing;
            var inSimulation = timing.InSimulation;
            var remainder = timing.TickRemainder;
            try
            {
                // The sidecar and both riders have independent interpolation targets during a diagonal turn.
                transforms.ActivateLerp(sidecar, seatTransform);
                transforms.ActivateLerp(rider, riderTransform);
                transforms.ActivateLerp(occupant, occupantTransform);
                transforms.SetLocalRotationNoLerp(motorbike, Direction.SouthEast.ToAngle());
                transforms.SetLocalPosition(sidecar, seatTransform.LocalPosition, seatTransform);
                transforms.SetLocalPosition(rider, riderTransform.LocalPosition, riderTransform);
                transforms.SetLocalPosition(occupant, occupantTransform.LocalPosition, occupantTransform);

                timing.InSimulation = false;
                foreach (var fraction in new[] { 0.25, 0.5, 0.75 })
                {
                    timing.TickRemainder = timing.TickPeriod * fraction;
                    transforms.FrameUpdate(1f / 20f);
                    Assert.That(buckle.IsBuckled(rider), Is.True);
                    Assert.That(buckle.IsBuckled(occupant), Is.True);
                    var origin = transforms.GetWorldPosition(motorbike);
                    var seatOffset = transforms.GetWorldPosition(sidecar) - origin;
                    var driverOffset = transforms.GetWorldPosition(rider) - origin;
                    var passengerOffset = transforms.GetWorldPosition(occupant) - origin;
                    Assert.That(Vector2.Distance(seatOffset, new Vector2(1, 18) / 32f), Is.LessThan(0.001f));
                    Assert.That(Vector2.Distance(driverOffset, new Vector2(-2, 3) / 32f), Is.LessThan(0.001f));
                    Assert.That(Vector2.Distance(passengerOffset, new Vector2(-3, 0) / 32f), Is.LessThan(0.001f));
                }

                // Even just to either side of a diagonal, the anchor must match the rendered four-way frame.
                foreach (var direction in DirectionExtensions.AllDirections)
                {
                    foreach (var delta in new[] { -0.01, 0, 0.01 })
                    {
                        var angle = (direction.ToAngle() + delta).Reduced().FlipPositive();
                        transforms.SetLocalRotationNoLerp(motorbike, angle);
                        var frame = SpriteComponent.Layer.GetDirection(RsiDirectionType.Dir4, angle);
                        var expected = frame switch
                        {
                            RsiDirection.South => new Vector2(18, -1),
                            RsiDirection.North => new Vector2(-18, 1),
                            RsiDirection.East => new Vector2(1, 18),
                            RsiDirection.West => new Vector2(-1, -18),
                            _ => throw new AssertionException($"Unexpected sidecar frame {frame}"),
                        };
                        var offset = transforms.GetWorldPosition(sidecar) - transforms.GetWorldPosition(motorbike);
                        Assert.That(Vector2.Distance(offset, expected / 32f), Is.LessThan(0.001f), $"{direction}");
                    }
                }
            }
            finally
            {
                timing.InSimulation = inSimulation;
                timing.TickRemainder = remainder;
            }
        });
        await server.WaitPost(() =>
        {
            var buckle = server.System<SharedBuckleSystem>();
            buckle.Unbuckle(driver, driver);
            buckle.Unbuckle(passenger, passenger);
        });
        await pair.RunTicksSync(8);
        await client.WaitAssertion(() =>
        {
            var buckle = client.System<SharedBuckleSystem>();
            Assert.That(buckle.IsBuckled(pair.ToClientUid(driver)), Is.False);
            Assert.That(buckle.IsBuckled(pair.ToClientUid(passenger)), Is.False);
        });
        await server.WaitPost(() => server.EntMan.DeleteEntity(map.MapUid));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task MotorbikeSupportsSeparatePassengerSeatAndExplodesAtItsDamageThreshold()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var hands = server.System<SharedHandsSystem>();
        var pulling = server.System<PullingSystem>();
        var buckle = server.System<SharedBuckleSystem>();
        var vehicles = server.System<MCVehicleOperatedSystem>();
        var sidecars = server.System<MCVehicleSidecarSystem>();
        var containers = server.System<SharedContainerSystem>();
        var transforms = server.System<SharedTransformSystem>();
        var joints = server.System<SharedJointSystem>();
        var mover = server.System<SharedMoverController>();
        var physics = server.System<SharedPhysicsSystem>();
        var bike = EntityUid.Invalid;
        var driver = EntityUid.Invalid;
        var passenger = EntityUid.Invalid;
        var part = EntityUid.Invalid;
        var wrench = EntityUid.Invalid;
        var driveStart = default(EntityCoordinates);
        var driverBodyType = default(BodyType);
        var passengerBodyType = default(BodyType);

        await server.WaitAssertion(() =>
        {
            var maps = server.System<SharedMapSystem>();
            for (var x = -1; x <= 2; x++)
            {
                for (var y = 0; y <= 2; y++)
                    maps.SetTile(map.Grid.Owner, map.Grid.Comp, map.GridCoords.Offset(new Vector2(x, y)), map.Tile.Tile);
            }

            var origin = map.GridCoords.Offset(new Vector2(0.5f, 0.5f));
            bike = entities.SpawnAtPosition("MCVehicleRiddenMotorbike", origin);
            driver = entities.SpawnAtPosition("MCMobHuman", origin.Offset(new Vector2(-0.85f, 0f)));
            passenger = entities.SpawnAtPosition("MCMobHuman", origin.Offset(new Vector2(1.25f, 0f)));
            driverBodyType = entities.GetComponent<PhysicsComponent>(driver).BodyType;
            passengerBodyType = entities.GetComponent<PhysicsComponent>(passenger).BodyType;
            part = entities.SpawnAtPosition("MCVehicleMotorbikeSidecar", origin);
            wrench = entities.SpawnAtPosition("Wrench", origin);
            Assert.That(hands.TryPickupAnyHand(driver, part), Is.True);

            UseOnBike(part);
            Assert.That(GetSidecarPart(), Is.Null);
        });
        await pair.RunTicksSync(3 * server.Timing.TickRate + 2);

        await server.WaitAssertion(() =>
        {
            Assert.That(GetSidecarPart(), Is.EqualTo(part));
            Assert.That(pulling.TryStartPull(driver, bike), Is.True);
            entities.EventBus.RaiseLocalEvent(bike, new InteractHandEvent(driver, bike), true);
            Assert.That(buckle.IsBuckled(driver), Is.False);
        });
        await pair.RunTicksSync(2 * server.Timing.TickRate + 2);

        await server.WaitAssertion(() =>
        {
            Assert.That(vehicles.IsOperatedBy(bike, driver), Is.True);
            Assert.That(pulling.GetPulling(driver), Is.Null);
            var mount = entities.GetComponent<MCVehicleSidecarMountComponent>(bike);
            var seat = mount.Seat!.Value;
            var joint = joints.CreateDistanceJoint(passenger, wrench);
            Assert.That(buckle.TryBuckle(passenger, passenger, seat), Is.True);
            Assert.That(entities.GetComponent<JointComponent>(passenger).Relay, Is.Null);
            joints.RemoveJoint(joint);
            Assert.That(sidecars.GetPassenger(bike), Is.EqualTo(passenger));
            Assert.That(vehicles.IsOperatedBy(bike, passenger), Is.False);
            Assert.That(entities.GetComponent<TransformComponent>(driver).ParentUid, Is.EqualTo(bike));
            Assert.That(entities.GetComponent<TransformComponent>(passenger).ParentUid, Is.EqualTo(seat));

            var poses = new (Direction Facing, Vector2 DriverPixels, Vector2 PassengerPixels)[]
            {
                (Direction.South, new Vector2(0, 3), new Vector2(15, 2)),
                (Direction.North, new Vector2(0, 3), new Vector2(-15, 2)),
                (Direction.East, new Vector2(-2, 3), new Vector2(-3, 0)),
                (Direction.West, new Vector2(2, 3), new Vector2(3, 0)),
                (Direction.NorthEast, new Vector2(-2, 3), new Vector2(-3, 0)),
                (Direction.SouthEast, new Vector2(-2, 3), new Vector2(-3, 0)),
                (Direction.NorthWest, new Vector2(2, 3), new Vector2(3, 0)),
                (Direction.SouthWest, new Vector2(2, 3), new Vector2(3, 0)),
            };
            foreach (var (facing, driverPixels, passengerPixels) in poses)
            {
                transforms.SetLocalRotation(bike, facing.ToAngle());
                var origin = transforms.GetWorldPosition(bike);
                Assert.That(Vector2.Distance(transforms.GetWorldPosition(driver), origin + driverPixels / 32f),
                    Is.LessThan(0.001f), $"Driver placement facing {facing}");
                Assert.That(Vector2.Distance(transforms.GetWorldPosition(passenger), origin + passengerPixels / 32f),
                    Is.LessThan(0.001f), $"Passenger placement facing {facing}");
            }
            transforms.SetLocalRotation(bike, Direction.South.ToAngle());

            var fuel = entities.GetComponent<MCVehicleRiddenComponent>(bike);
            var transform = entities.GetComponent<TransformComponent>(bike);
            var driverPosition = transforms.GetWorldPosition(driver);
            var passengerPosition = transforms.GetWorldPosition(passenger);
            transforms.SetCoordinates(bike, transform.Coordinates.Offset(Vector2.UnitY));
            Assert.That(fuel.Fuel, Is.EqualTo(999f));
            Assert.That(Vector2.Distance(transforms.GetWorldPosition(driver), driverPosition + Vector2.UnitY),
                Is.LessThan(0.001f));
            Assert.That(Vector2.Distance(transforms.GetWorldPosition(passenger), passengerPosition + Vector2.UnitY),
                Is.LessThan(0.001f));

            var can = entities.SpawnAtPosition("MCReagentContainerJerrycanEmpty", transform.Coordinates);
            var solutions = server.System<SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetDrainableSolution(can, out var solution, out var contents), Is.True);
            Assert.That(solutions.TryAddReagent(solution!.Value, "Water", FixedPoint2.New(10)), Is.True);
            UseOnBike(can);
            Assert.That(fuel.Fuel, Is.EqualTo(999f));
            Assert.That(solutions.TryAddReagent(solution.Value, "WeldingFuel", FixedPoint2.New(30)), Is.True);
            UseOnBike(can);
            Assert.That(fuel.Fuel, Is.EqualTo(1000f));
            Assert.That(contents!.GetTotalPrototypeQuantity("Water"), Is.EqualTo(FixedPoint2.New(10)));
            Assert.That(contents.GetTotalPrototypeQuantity("WeldingFuel"), Is.EqualTo(FixedPoint2.New(10)));

            var gravity = entities.EnsureComponent<GravityComponent>(map.Grid.Owner);
            server.System<GravitySystem>().EnableGravity(map.Grid.Owner, gravity);
            driveStart = transform.Coordinates;
            mover.SetVelocityDirection((bike, entities.GetComponent<InputMoverComponent>(bike)),
                Direction.East, 0, true);
        });
        await pair.RunTicksSync(6);

        await server.WaitAssertion(() =>
        {
            Assert.That(vehicles.IsOperatedBy(bike, driver), Is.True);
            Assert.That(sidecars.GetPassenger(bike), Is.EqualTo(passenger));
            Assert.That(entities.GetComponent<PhysicsComponent>(driver).BodyType, Is.EqualTo(BodyType.Kinematic));
            Assert.That(entities.GetComponent<PhysicsComponent>(passenger).BodyType, Is.EqualTo(BodyType.Kinematic));
            var bikePosition = transforms.GetWorldPosition(bike);
            Assert.That(bikePosition.X, Is.GreaterThan(transforms.ToMapCoordinates(driveStart).Position.X + 0.05f));
            Assert.That(Vector2.Distance(transforms.GetWorldPosition(driver), bikePosition + new Vector2(-2, 3) / 32f),
                Is.LessThan(0.001f));
            Assert.That(Vector2.Distance(transforms.GetWorldPosition(passenger), bikePosition + new Vector2(-3, 0) / 32f),
                Is.LessThan(0.001f));

            mover.SetVelocityDirection((bike, entities.GetComponent<InputMoverComponent>(bike)),
                Direction.East, 0, false);
            physics.SetLinearVelocity(bike, Vector2.Zero);
            transforms.SetCoordinates(bike, driveStart);
            buckle.Unbuckle(driver, driver);
            Assert.That(entities.GetComponent<PhysicsComponent>(driver).BodyType, Is.EqualTo(driverBodyType));
            Assert.That(hands.TryPickupAnyHand(driver, wrench), Is.True);
            UseOnBike(wrench);
            Assert.That(GetSidecarPart(), Is.EqualTo(part));
        });
        await pair.RunTicksSync(3 * server.Timing.TickRate + 2);

        await server.WaitAssertion(() =>
        {
            Assert.That(GetSidecarPart(), Is.EqualTo(part));
            buckle.Unbuckle(passenger, passenger);
            Assert.That(entities.GetComponent<PhysicsComponent>(passenger).BodyType, Is.EqualTo(passengerBodyType));
            UseOnBike(wrench);
        });
        await pair.RunTicksSync(3 * server.Timing.TickRate + 2);

        await server.WaitAssertion(() =>
        {
            Assert.That(GetSidecarPart(), Is.Null);
            Assert.That(entities.GetComponent<MCVehicleSidecarMountComponent>(bike).Seat, Is.Null);
            Assert.That(entities.EntityExists(part), Is.True);

            var explosive = entities.GetComponent<ExplosiveComponent>(bike);
            Assert.That(explosive.Exploded, Is.False);
            var damage = new DamageSpecifier { DamageDict = { ["MCBrute"] = 200 } };
            server.System<DamageableSystem>().TryChangeDamage(bike, damage, true);
            Assert.That(explosive.Exploded, Is.True);
        });

        await pair.CleanReturnAsync();
        EntityUid? GetSidecarPart() =>
            ((ContainerSlot) containers.GetContainer(bike, "motorbike-sidecar")).ContainedEntity;

        void UseOnBike(EntityUid item)
        {
            var coordinates = entities.GetComponent<TransformComponent>(bike).Coordinates;
            var interaction = new InteractUsingEvent(driver, item, bike, coordinates);
            entities.EventBus.RaiseLocalEvent(bike, interaction, true);
            Assert.That(interaction.Handled, Is.True);
        }
    }
}
