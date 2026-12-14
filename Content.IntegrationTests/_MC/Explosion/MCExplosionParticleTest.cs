using System.Linq;
using System.Numerics;
using Content.Client._MC.Particles;
using Content.Client.Explosion;
using Content.Server.Explosion.EntitySystems;
using Content.Shared._MC.Explosion;
using Content.Shared._MC.Particles;
using Content.Shared._MC.Particles.Events;
using Content.Shared._RMC14.Explosion;
using Content.Shared.Explosion.Components;
using Content.Shared.Maps;
using Robust.Client.ResourceManagement;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

namespace Content.IntegrationTests._MC.Explosion;

public sealed class MCExplosionParticleTest
{
    [Test]
    public async Task ExplosionProfileSelectsEffectsBySurfaceAndRadius()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });

        await pair.Client.WaitAssertion(() =>
        {
            var profile = pair.Client.ProtoMan.Index<MCExplosionParticleProfilePrototype>("MCExplosionParticles");
            var dust = profile.Surfaces[MCExplosionSurface.Dust];
            var snow = profile.Surfaces[MCExplosionSurface.Snow];
            var water = profile.Surfaces[MCExplosionSurface.Water];

            Assert.That(dust.Wave?.Id, Is.EqualTo("MCParticleBlastWave"));
            Assert.That(snow.Wave, Is.EqualTo(dust.Wave));
            Assert.That(water.Wave?.Id, Is.EqualTo("MCParticleBlastWaterWave"));

            AssertEffects(dust, 5, "MCParticleBlastSmallSmoke", "MCParticleBlastDust");
            AssertEffects(dust, 6, "MCParticleBlastFlash", "MCParticleBlastSmoke",
                "MCParticleBlastDust", "MCParticleBlastTallDust");
            AssertEffects(snow, 5, "MCParticleBlastSmallSmoke", "MCParticleBlastSnow");
            AssertEffects(snow, 6, "MCParticleBlastFlash", "MCParticleBlastSmoke", "MCParticleBlastSnow");
            AssertEffects(water, 5, "MCParticleBlastTallWater");
            AssertEffects(water, 6, "MCParticleBlastWater");

            var tinted = profile.Surfaces.Values.SelectMany(set => set.Effects)
                .Where(rule => rule.UseTileTint)
                .Select(rule => rule.Effect.Id);
            Assert.That(tinted, Is.EquivalentTo(new[] { "MCParticleBlastDust", "MCParticleBlastTallDust" }));
        });

        await pair.CleanReturnAsync();
    }

    private static void AssertEffects(MCExplosionParticleSet set, int radius, params string[] expected)
    {
        var effects = set.Effects.Where(rule => rule.MatchesRadius(radius)).Select(rule => rule.Effect.Id);
        Assert.That(effects, Is.EqualTo(expected), $"Unexpected effects at radius {radius}");
    }

    [Test]
    public async Task GrenadeOnOfficeTileUsesDustAndDelayedOrdnanceSurvivesWaveSaturation()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });

        var (server, client) = pair;
        var map = await pair.CreateTestMap(tile: "CMFloorOffice");
        var explosions = server.System<ExplosionSystem>();
        var particles = client.System<MCParticleSystem>();
        var resources = client.ResolveDependency<IResourceCache>();
        var tiles = server.ResolveDependency<ITileDefinitionManager>();
        EntityUid? previous = null;
        await server.WaitAssertion(() =>
        {
            Assert.That(((ContentTileDefinition) tiles["CMFloorOffice"]).ExplosionSurface,
                Is.EqualTo(MCExplosionSurface.Dust));
            Assert.That(((ContentTileDefinition) tiles["RMCPlanetSnow2"]).ExplosionSurface,
                Is.EqualTo(MCExplosionSurface.Snow));
            Assert.That(((ContentTileDefinition) tiles["RMCPlanetDesertWaterShore0"]).ExplosionSurface,
                Is.EqualTo(MCExplosionSurface.Water));

            var session = server.PlayerMan.Sessions.Single();
            previous = session.AttachedEntity;
            var observer = server.EntMan.SpawnEntity("MobObserver", map.GridCoords.Offset(new Vector2(8f, 0f)));
            server.PlayerMan.SetAttachedEntity(session, observer);

            var grenade = server.EntMan.SpawnAtPosition("MCGrenadeHedp", map.GridCoords.Offset(new Vector2(0.5f)));
            server.EntMan.EnsureComponent<CMExplosionEffectComponent>(grenade);
            explosions.TriggerExplosive(grenade);

            var hasLegacyEffect = server.EntMan.EntityQuery<MetaDataComponent>().Any(meta =>
                meta.EntityPrototype?.ID is "CMExplosionEffectGrenade" or "RMCExplosionEffectGrenadeShockWave"
                    or "CMExplosionEffectShrapnel1" or "CMExplosionEffectShrapnel2");
            Assert.That(hasLegacyEffect, Is.False);

            var channel = session.Channel;
            var wave = new MCExplosionWavePoint(map.MapCoords.Position + Vector2.UnitX, 0.6f);
            var points = Enumerable.Repeat(wave, 36).ToList();
            var blast = new MCExplosionParticleData(map.MapCoords, "MCExplosionParticles", 6,
                null, MCExplosionSurface.Dust, points);
            for (var i = 0; i < 8; i++)
            {
                server.EntMan.EntityNetManager.SendSystemNetworkMessage(new MCExplosionParticlesEvent(blast), channel);
            }

            var burst = new MCParticleBurst("MCParticleDropshipDescent", map.MapCoords, default, Color.White, 1f);
            server.EntMan.EntityNetManager.SendSystemNetworkMessage(new MCParticleBurstEvent(burst), channel);
        });

        await pair.RunTicksSync(5);
        await client.WaitAssertion(() =>
        {
            var visuals = client.EntMan.EntityQuery<ExplosionVisualsComponent, ExplosionVisualsTexturesComponent>();
            var (blast, textures) = visuals
                .Single(visual => visual.Item1.ExplosionType == "MC");

            Assert.That(blast.Intensity, Is.Not.Empty);
            Assert.That(blast.Tiles, Is.Empty);
            Assert.That(blast.SpaceTiles, Is.Null);
            Assert.That(textures.FireFrames, Is.Empty);

            particles.FrameUpdate(0.35f);
            particles.FrameUpdate(0.35f);

            var rsiPaths = resources.GetAllResources<RSIResource>().Select(entry => entry.Key).ToHashSet();
            Assert.That(rsiPaths, Does.Contain(new ResPath("/Textures/_MC/Effects/Particles/smoke_64.rsi")));
            Assert.That(rsiPaths, Does.Contain(new ResPath("/Textures/_MC/Effects/Particles/smoke_96.rsi")));
            Assert.That(rsiPaths, Does.Contain(new ResPath("/Textures/_MC/Effects/Particles/explosion_flash.rsi")));
            Assert.That(rsiPaths, Does.Contain(new ResPath("/Textures/_MC/Effects/Particles/plume.rsi")));
            var rocket = new ResPath("/Textures/_MC/Objects/Weapons/Guns/Ammunition/Rockets/rl160_shell.rsi");
            Assert.That(rsiPaths, Does.Contain(rocket));
        });

        await server.WaitPost(() =>
        {
            server.PlayerMan.SetAttachedEntity(server.PlayerMan.Sessions.Single(), previous);
            server.EntMan.DeleteEntity(map.MapUid);
        });
        await pair.CleanReturnAsync();
    }
}
