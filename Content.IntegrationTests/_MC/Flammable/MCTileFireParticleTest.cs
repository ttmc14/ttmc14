using System.Linq;
using Content.Client._MC.Particles;
using Content.Shared._MC.Particles;
using Content.Shared._RMC14.Atmos;
using Robust.Client.ResourceManagement;
using Robust.Shared.GameObjects;
using Robust.Shared.Utility;

namespace Content.IntegrationTests._MC.Flammable;

public sealed class MCTileFireParticleTest
{
    [Test]
    public async Task TileFireEmitsParticlesUntilExtinguished()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });

        var (server, client) = pair;
        var map = await pair.CreateTestMap();
        var flammable = server.System<SharedRMCFlammableSystem>();
        var particles = client.System<MCParticleSystem>();
        var resources = client.ResolveDependency<IResourceCache>();
        var fire = EntityUid.Invalid;

        await server.WaitPost(() => fire = server.EntMan.SpawnAtPosition("MCFireFlamethrowerBlue", map.GridCoords));
        await pair.RunTicksSync(5);
        var clientFire = pair.ToClientUid(fire);

        await client.WaitAssertion(() =>
        {
            var emitter = client.EntMan.GetComponent<Shared._MC.Particles.Components.MCParticleEmitterComponent>(clientFire);
            Assert.That(emitter.Effect.Id, Is.EqualTo("MCParticleTileFire"));
            Assert.That(emitter.UseLightColor, Is.True);

            particles.FrameUpdate(0.5f);
            var rsiPaths = resources.GetAllResources<RSIResource>().Select(entry => entry.Key).ToHashSet();
            Assert.That(rsiPaths, Does.Contain(new ResPath("/Textures/_MC/Effects/Particles/smoke_32.rsi")));
            Assert.That(rsiPaths, Does.Contain(new ResPath("/Textures/_MC/Effects/particles.rsi")));
        });

        await server.WaitPost(() => flammable.SetIntensityDuration(fire, intensity: null, duration: 0));
        await pair.RunTicksSync(5);
        await client.WaitAssertion(() => Assert.That(client.EntMan.Deleted(clientFire), Is.True));

        await server.WaitPost(() => server.EntMan.DeleteEntity(map.MapUid));
        await pair.CleanReturnAsync();
    }
}
