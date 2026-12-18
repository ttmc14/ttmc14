#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Server.Light.EntitySystems;
using Content.Shared._MC.Particles.Events;
using Content.Shared.Damage;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests._MC.Lighting;

public sealed class MCElectricalBreakParticleTest
{
    [Test]
    public async Task BreakingLampsAndApcsEmitsSparksAtTheVisibleFixtures()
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
        var bursts = new List<MCParticleBurstEvent>();
        var expectedApcPositions = new List<Vector2>();
        var expectedLampBursts = new List<(Vector2 Position, Color? Tint)>();
        EntityUid? previous = null;

        void RecordBurst(object? sender, object message)
        {
            if (message is MCParticleBurstEvent
                { Burst.Effect.Id: "MCParticleApcBreak" or "MCParticleLightBreak" } burst)
            {
                bursts.Add(burst);
            }
        }

        await client.WaitPost(() => client.EntMan.EntityNetManager.ReceivedSystemMessage += RecordBurst);
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var session = server.PlayerMan.Sessions.Single();
            previous = session.AttachedEntity;
            var observer = entities.SpawnAttachedTo("MobObserver", position.Offset(Vector2.UnitX));
            server.PlayerMan.SetAttachedEntity(session, observer);

            var transforms = server.System<SharedTransformSystem>();
            var origin = transforms.ToMapCoordinates(position);
            var damageable = server.System<DamageableSystem>();
            var lights = server.System<PoweredLightSystem>();
            var damage = new DamageSpecifier { DamageDict = { ["MCBrute"] = 100 } };
            (Direction Facing, Vector2 FrameCenter)[] frames =
            [
                (Direction.South, new Vector2(-0.5f, 19.5f)),
                (Direction.North, new Vector2(0.5f, -6f)),
                (Direction.East, new Vector2(-12.5f, 5.5f)),
                (Direction.West, new Vector2(12.5f, 5.5f)),
            ];

            foreach (var (facing, frameCenter) in frames)
            {
                var rotation = facing.ToAngle();
                var apc = entities.SpawnAttachedTo("MCApc", position, rotation: rotation);
                damageable.TryChangeDamage(apc, damage, true);
                expectedApcPositions.Add(origin.Position + rotation.RotateVec(-Vector2.UnitY) + frameCenter / 32f);

                var bulb = entities.SpawnAttachedTo("MCLightFixtureSmallBlue", position, rotation: rotation);
                Assert.That(lights.TryDestroyBulb(bulb), Is.True);
                var bulbCenter = origin.Position + rotation.RotateVec(new Vector2(0f, -11.5f / 32f));
                expectedLampBursts.Add((bulbCenter, Color.FromHex("#D2E3EC")));

                var tube = entities.SpawnAttachedTo("MCLightFixture", position, rotation: rotation);
                Assert.That(lights.TryDestroyBulb(tube), Is.True);
                var tubeCenter = origin.Position + rotation.RotateVec(new Vector2(0f, -14.5f / 32f));
                expectedLampBursts.Add((tubeCenter, null));
            }
        });

        await pair.RunTicksSync(5);
        await client.WaitAssertion(() =>
        {
            var apcBursts = bursts.Where(burst => burst.Burst.Effect.Id == "MCParticleApcBreak").ToArray();
            Assert.That(apcBursts, Has.Length.EqualTo(expectedApcPositions.Count));
            foreach (var expected in expectedApcPositions)
            {
                Assert.That(apcBursts.Any(burst => burst.Burst.Position.MapId == map.MapId &&
                    Vector2.Distance(burst.Burst.Position.Position, expected) < 0.001f), Is.True);
            }

            var lampBursts = bursts.Where(burst => burst.Burst.Effect.Id == "MCParticleLightBreak").ToArray();
            Assert.That(lampBursts, Has.Length.EqualTo(expectedLampBursts.Count));
            foreach (var (expected, tint) in expectedLampBursts)
            {
                var lampBurst = lampBursts.Single(burst => burst.Burst.Position.MapId == map.MapId &&
                    Vector2.Distance(burst.Burst.Position.Position, expected) < 0.001f);
                if (tint is { } color)
                    Assert.That(lampBurst.Burst.Tint, Is.EqualTo(color));
            }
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
