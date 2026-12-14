using Content.Client._MC.Particles;
using Content.Shared._MC._Config;
using Content.Shared._MC.Weapons.Range.Effects;
using Content.Shared._MC.Weapons.Range.Effects.Events;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests._MC.Weapons.Range.Effects;

public sealed class MCMuzzleParticleTest
{
    /// <summary>
    /// Checks that sustained emitters leave room for muzzle effects at low quality.
    /// </summary>
    [Test]
    public async Task SustainedFireLeavesRoomForMuzzleParticlesAtLowQuality()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });

        var (server, client) = pair;
        var map = await pair.CreateTestMap();
        var config = client.ResolveDependency<IConfigurationManager>();
        var particles = client.System<MCParticleSystem>();

        await client.WaitAssertion(() =>
        {
            var gun = client.EntMan.SpawnEntity("MCWeaponRifleAR12", map.CGridCoords);
            var previous = config.GetCVar(MCConfigVars.ParticleQuality);
            var emitters = new EntityUid[400];
            try
            {
                config.SetCVar(MCConfigVars.ParticleQuality, 3);
                for (var i = 0; i < emitters.Length; i++)
                {
                    emitters[i] = client.EntMan.SpawnEntity(null, map.CGridCoords);
                    particles.SetEmitter(emitters[i], "MCParticleTileFire");
                }

                particles.FrameUpdate(1.3f);
                config.SetCVar(MCConfigVars.ParticleQuality, 1);
                var flash = new GunMuzzleFlashRenderEvent(map.MapCoords, default);
                client.EntMan.EventBus.RaiseLocalEvent(gun, ref flash);
                Assert.That(flash.Handled, Is.True);

                particles.FrameUpdate(1.3f);
                flash = new GunMuzzleFlashRenderEvent(map.MapCoords, default);
                client.EntMan.EventBus.RaiseLocalEvent(gun, ref flash);
                Assert.That(flash.Handled, Is.True);
            }
            finally
            {
                config.SetCVar(MCConfigVars.ParticleQuality, 0);
                config.SetCVar(MCConfigVars.ParticleQuality, previous);
                foreach (var emitter in emitters)
                {
                    if (emitter.IsValid())
                    {
                        client.EntMan.DeleteEntity(emitter);
                    }
                }

                client.EntMan.DeleteEntity(gun);
            }
        });

        await server.WaitPost(() => server.EntMan.DeleteEntity(map.MapUid));
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Checks that both sides load the muzzle component and only the client replaces the default flash.
    /// </summary>
    [Test]
    public async Task MuzzleParticlesReplaceTheDefaultFlashWhenEnabled()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });

        var (server, client) = pair;
        var map = await pair.CreateTestMap();
        var config = client.ResolveDependency<IConfigurationManager>();

        var serverGun = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            serverGun = server.EntMan.SpawnEntity("MCWeaponRifleAR12", map.GridCoords);
            Assert.That(server.EntMan.HasComponent<MCParticleOnMuzzleComponent>(serverGun), Is.True);

            var flash = new GunMuzzleFlashRenderEvent(map.MapCoords, default);
            server.EntMan.EventBus.RaiseLocalEvent(serverGun, ref flash);
            Assert.That(flash.Handled, Is.False);
        });

        await pair.RunTicksSync(5);
        var gun = pair.ToClientUid(serverGun);

        await client.WaitAssertion(() =>
        {
            Assert.That(client.EntMan.HasComponent<MCParticleOnMuzzleComponent>(gun), Is.True);
            var empty = client.EntMan.SpawnEntity(null, map.CGridCoords);
            var previous = config.GetCVar(MCConfigVars.ParticleQuality);
            try
            {
                config.SetCVar(MCConfigVars.ParticleQuality, 0);
                var flash = new GunMuzzleFlashRenderEvent(map.MapCoords, default);
                client.EntMan.EventBus.RaiseLocalEvent(gun, ref flash);
                Assert.That(flash.Handled, Is.False);

                config.SetCVar(MCConfigVars.ParticleQuality, 3);
                client.EntMan.EventBus.RaiseLocalEvent(empty, ref flash);
                Assert.That(flash.Handled, Is.False);

                client.EntMan.EventBus.RaiseLocalEvent(gun, ref flash);
                Assert.That(flash.Handled, Is.True);
            }
            finally
            {
                config.SetCVar(MCConfigVars.ParticleQuality, previous);
                client.EntMan.DeleteEntity(empty);
            }
        });

        await server.WaitPost(() => server.EntMan.DeleteEntity(map.MapUid));
        await pair.CleanReturnAsync();
    }
}
