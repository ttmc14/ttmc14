using System.Linq;
using System.Numerics;
using Content.Client._MC.Particles;
using Content.Server.Fluids.Components;
using Content.Server.Fluids.EntitySystems;
using Content.Shared._MC.Particles;
using Content.Shared.Item.ItemToggle;
using Robust.Client.ResourceManagement;
using Robust.Shared.GameObjects;
using Robust.Shared.Utility;

namespace Content.IntegrationTests._MC.Flammable;

public sealed class MCExtinguisherParticleTest
{
    [Test]
    public async Task ExtinguisherSprayEmitsMistAndDroplets()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });

        var (server, client) = pair;
        var map = await pair.CreateTestMap();
        var spray = server.System<SpraySystem>();
        var toggle = server.System<ItemToggleSystem>();
        var particles = client.System<MCParticleSystem>();
        var resources = client.ResolveDependency<IResourceCache>();
        var vapor = EntityUid.Invalid;

        await server.WaitAssertion(() =>
        {
            var user = server.EntMan.SpawnAtPosition("MCMobHuman", map.GridCoords);
            var extinguisher = server.EntMan.SpawnAtPosition("CMFireExtinguisherPortable", map.GridCoords);
            Assert.That(toggle.TryActivate(extinguisher, user, predicted: false), Is.True);
            spray.Spray((extinguisher, server.EntMan.GetComponent<SprayComponent>(extinguisher)), user,
                map.MapCoords.Offset(new Vector2(4f, 0f)));

            vapor = server.EntMan.EntityQuery<MetaDataComponent, TransformComponent>()
                .First(entry => entry.Item1.EntityPrototype?.ID == "RMCExtinguisherSpray" &&
                    entry.Item2.MapID == map.MapId).Item1.Owner;
        });

        await pair.RunTicksSync(5);
        var clientVapor = pair.ToClientUid(vapor);
        await client.WaitAssertion(() =>
        {
            var emitter = client.EntMan.GetComponent<Shared._MC.Particles.Components.MCParticleEmitterComponent>(clientVapor);
            Assert.That(emitter.Effect.Id, Is.EqualTo("MCParticleExtinguisherSpray"));

            particles.FrameUpdate(0.15f);
            Assert.That(resources.GetAllResources<RSIResource>().Select(entry => entry.Key),
                Does.Contain(new ResPath("/Textures/_MC/Effects/particles.rsi")));
        });

        await server.WaitPost(() => server.EntMan.DeleteEntity(map.MapUid));
        await pair.CleanReturnAsync();
    }
}
