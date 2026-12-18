using System.Numerics;
using Content.Client._MC.Xeno.Abilities;
using Content.Shared._MC.Xeno.Abilities.Warlock.Blast;
using Content.Shared._MC.Xeno.Abilities.Wraith.Banish;
using Content.Shared._MC.Xeno.Abilities.Wraith.Rewind;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests._MC.Xeno;

[TestFixture]
public sealed class MCXenoPreviewTest
{
    /// <summary>
    /// Checks that the overlay resolves finite ranges for entity actions with an unlimited action range.
    /// </summary>
    [Test]
    public async Task WraithPreviewUsesAbilityRanges()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            Connected = true,
            NoLoadTestPrototypes = true,
        });
        var (server, client) = pair;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        await client.WaitAssertion(() =>
        {
            var entities = client.EntMan;
            var caster = entities.SpawnAttachedTo(null, map.CGridCoords);
            var banish = entities.AddComponent<MCXenoBanishComponent>(caster);
            var rewind = entities.AddComponent<MCXenoRewindComponent>(caster);
            var banishAction = entities.SpawnAttachedTo("MCActionXenoBanish", map.CGridCoords);
            var rewindAction = entities.SpawnAttachedTo("MCActionXenoRewind", map.CGridCoords);
            var overlay = client.ResolveDependency<IOverlayManager>().GetOverlay<MCXenoAbilityPreviewOverlay>();
            Assert.That(overlay.GetPreview(caster, banishAction, map.MapCoords).Range, Is.EqualTo(banish.Range));
            Assert.That(overlay.GetPreview(caster, rewindAction, map.MapCoords).Range, Is.EqualTo(rewind.Range));
        });

        await server.WaitPost(() => server.System<SharedMapSystem>().DeleteMap(map.MapId));
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Checks the blast preview stops at a wall and reaches the cursor when the path is clear.
    /// </summary>
    [Test]
    public async Task PsychicBlastPreviewStopsAtFirstWall()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            Connected = true,
            NoLoadTestPrototypes = true,
        });
        var (server, client) = pair;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        await client.WaitAssertion(() =>
        {
            var entities = client.EntMan;
            var caster = entities.SpawnAttachedTo(null, map.CGridCoords.Offset(new Vector2(-2f, 0.5f)));
            var blast = entities.AddComponent<MCXenoBlastComponent>(caster);
            var action = entities.SpawnAttachedTo("MCActionXenoPsychicBlast", map.CGridCoords);
            var overlay = client.ResolveDependency<IOverlayManager>().GetOverlay<MCXenoAbilityPreviewOverlay>();
            var transform = client.System<SharedTransformSystem>();
            var cursor = transform.ToMapCoordinates(map.CGridCoords.Offset(new Vector2(2f, 0.5f)));
            var clear = overlay.GetPreview(caster, action, cursor);
            Assert.That(clear.Impact, Is.EqualTo(cursor.Position));
            Assert.That(clear.Radius, Is.EqualTo(blast.EffectRange));

            entities.SpawnAttachedTo("CMWallMetal", map.CGridCoords.Offset(new Vector2(0.5f, 0.5f)));
            var blocked = overlay.GetPreview(caster, action, cursor);
            Assert.That(blocked.Impact, Is.Not.Null);
            Assert.That(blocked.Impact.Value.X, Is.EqualTo(0f).Within(0.1f));
            Assert.That(blocked.Impact.Value.Y, Is.EqualTo(cursor.Position.Y).Within(0.01f));
            Assert.That(blocked.Radius, Is.EqualTo(blast.EffectRange));
        });

        await server.WaitPost(() => server.System<SharedMapSystem>().DeleteMap(map.MapId));
        await pair.CleanReturnAsync();
    }
}
