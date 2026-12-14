using Content.Shared._MC.Particles.Components;
using Content.Shared._MC.Shuttles.Landing;
using Content.Shared._MC.Shuttles.Landing.Events;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests._MC.Shuttles.Landing;

public sealed class MCDropshipLandingParticleTest
{
    /// <summary>
    /// Checks that only server approach events change the replicated landing emitter.
    /// </summary>
    [Test]
    public async Task LandingEmitterStartsAndStopsWithDropshipApproach()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });

        var (server, client) = pair;
        var map = await pair.CreateTestMap();
        var destination = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            destination = server.EntMan.SpawnEntity("MCDropshipDestination", map.GridCoords);
            Assert.That(server.EntMan.HasComponent<MCParticleEmitterComponent>(destination), Is.False);

            var approach = new DropshipDestinationApproachEvent(true);
            server.EntMan.EventBus.RaiseLocalEvent(destination, ref approach);
        });

        await pair.RunTicksSync(5);
        var replica = pair.ToClientUid(destination);
        await client.WaitAssertion(() =>
        {
            Assert.That(client.EntMan.HasComponent<MCDropshipLandingParticlesComponent>(replica), Is.True);
            var emitter = client.EntMan.GetComponent<MCParticleEmitterComponent>(replica);
            Assert.That(emitter.Enabled, Is.True);
            Assert.That(emitter.Effect.Id, Is.EqualTo("MCParticleLandingDust"));

            var localStop = new DropshipDestinationApproachEvent(false);
            client.EntMan.EventBus.RaiseLocalEvent(replica, ref localStop);
            Assert.That(emitter.Enabled, Is.True);
        });

        await server.WaitPost(() =>
        {
            var approach = new DropshipDestinationApproachEvent(false);
            server.EntMan.EventBus.RaiseLocalEvent(destination, ref approach);
        });

        await pair.RunTicksSync(5);
        await client.WaitAssertion(() =>
        {
            var emitter = client.EntMan.GetComponent<MCParticleEmitterComponent>(replica);
            Assert.That(emitter.Enabled, Is.False);
        });

        await server.WaitPost(() => server.EntMan.DeleteEntity(map.MapUid));
        await pair.CleanReturnAsync();
    }
}
