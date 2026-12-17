#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client._MC.ASRS;
using Content.Server.Storage.Components;
using Content.Shared._MC.ASRS;
using Content.Shared._MC.ASRS.Components;
using Content.Shared._MC.ASRS.Systems;
using Content.Shared._MC.Particles.Events;
using Robust.Client.ComponentTrees;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Components;

namespace Content.IntegrationTests._MC.ASRS;

public sealed class MCASRSDropAnimationTest
{
    /// <summary>
    /// Checks that the crate remains visible during descent and emits one burst on touchdown.
    /// </summary>
    [Test]
    public async Task BeaconCrateDescendsBeforeLandingBurst()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });

        var (server, client) = pair;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var target = map.GridCoords.Offset(new Vector2(0.5f));
        var landingPosition = default(MapCoordinates);
        var crate = EntityUid.Invalid;
        var visual = EntityUid.Invalid;
        var bursts = new List<MapCoordinates>();
        EntityUid? previous = null;

        void OnSystemMessage(object? sender, object message)
        {
            if (message is MCParticleBurstEvent { Burst.Effect.Id: "MCParticleSupplyLandingDust" } burst)
            {
                bursts.Add(burst.Burst.Position);
            }
        }

        await client.WaitPost(() => client.EntMan.EntityNetManager.ReceivedSystemMessage += OnSystemMessage);
        await server.WaitAssertion(() =>
        {
            var session = server.PlayerMan.Sessions.Single();
            previous = session.AttachedEntity;
            var observer = server.EntMan.SpawnEntity("MobObserver", target.Offset(new Vector2(2f, 0f)));
            server.PlayerMan.SetAttachedEntity(session, observer);

            var drops = server.System<MCASRSDropSystem>();
            var entry = new MCASRSEntry { Cost = 1, Entities = ["Wrench"] };
            var request = MCASRSRequest.Create("Tester", "Beacon delivery", new Dictionary<int, int> { [0] = 1 },
                [entry], drops.CrateCapacity);
            Assert.That(request, Is.Not.Null);

            var beacon = server.EntMan.SpawnEntity("MCBeaconSupply", target);
            drops.Drop(request!, beacon);
            crate = server.EntMan.AllEntities<MCASRSDroppedComponent>().Single().Owner;
            landingPosition = server.System<SharedTransformSystem>().ToMapCoordinates(target);
        });

        await pair.RunSeconds(1.75f);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.AllEntities<MCASRSDropAnimationComponent>(), Is.Empty);
            Assert.That(server.EntMan.GetComponent<TransformComponent>(crate).MapID, Is.Not.EqualTo(map.MapId));
        });

        await pair.RunSeconds(0.5f);
        await server.WaitAssertion(() =>
        {
            var drop = server.EntMan.GetComponent<MCASRSDroppedComponent>(crate);
            var animation = server.EntMan.AllEntities<MCASRSDropAnimationComponent>().Single();
            visual = animation.Owner;
            Assert.That(animation.Comp.LandingTime, Is.EqualTo(drop.DropTime));
            Assert.That(server.EntMan.GetComponent<TransformComponent>(visual).ParentUid, Is.EqualTo(map.MapUid));
            Assert.That(server.EntMan.HasComponent<PhysicsComponent>(visual), Is.False);
        });
        var clientVisual = pair.ToClientUid(visual);
        var renderer = client.System<MCASRSDropAnimationSystem>();
        var spriteTree = client.System<SpriteTreeSystem>();

        float GetVisibleHeight()
        {
            renderer.FrameUpdate(0f);
            var sprite = client.EntMan.GetComponent<SpriteComponent>(clientVisual);
            var bounds = Box2.CenteredAround(landingPosition.Position + sprite.Offset, new Vector2(0.2f));
            var visible = spriteTree.QueryAabb(landingPosition.MapId, bounds, approx: false);
            Assert.That(visible.Any(entry => entry.Uid == clientVisual), Is.True);
            return sprite.Offset.Y;
        }

        await client.WaitAssertion(() =>
        {
            var sprite = client.EntMan.GetComponent<SpriteComponent>(clientVisual);
            Assert.That(sprite.DrawDepth, Is.EqualTo((int) Content.Shared.DrawDepth.DrawDepth.Overlays));
            Assert.That(GetVisibleHeight(), Is.GreaterThan(3f));
        });

        await server.WaitPost(() =>
        {
            var transforms = server.System<SharedTransformSystem>();
            transforms.SetWorldPosition(map.Grid, new Vector2(1f, 0f));
            landingPosition = transforms.ToMapCoordinates(target);
        });
        await pair.RunSeconds(0.5f);
        await client.WaitAssertion(() => Assert.That(GetVisibleHeight(), Is.InRange(1.5f, 3.1f)));

        await pair.RunSeconds(0.5f);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.GetComponent<TransformComponent>(crate).MapID, Is.Not.EqualTo(map.MapId));
        });
        await client.WaitAssertion(() =>
        {
            Assert.That(GetVisibleHeight(), Is.InRange(0f, 1.3f));
            Assert.That(bursts, Is.Empty);
        });

        await pair.RunSeconds(0.5f);
        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.GetComponent<TransformComponent>(crate).Coordinates, Is.EqualTo(target));
            Assert.That(server.EntMan.HasComponent<MCASRSDroppedComponent>(crate), Is.False);
            Assert.That(server.EntMan.EntityExists(visual), Is.False);
            var storage = server.EntMan.GetComponent<EntityStorageComponent>(crate);
            Assert.That(storage.Contents.ContainedEntities, Has.Count.EqualTo(1));
        });
        await client.WaitAssertion(() => Assert.That(bursts, Is.EqualTo(new[] { landingPosition })));

        await client.WaitPost(() => client.EntMan.EntityNetManager.ReceivedSystemMessage -= OnSystemMessage);
        await server.WaitPost(() =>
        {
            server.PlayerMan.SetAttachedEntity(server.PlayerMan.Sessions.Single(), previous);
            server.System<SharedMapSystem>().DeleteMap(map.MapId);
        });
        await pair.CleanReturnAsync();
    }
}
