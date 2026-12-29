using System.Linq;
using System.Numerics;
using Content.Shared._MC.Xeno.Abilities.Wraith.Banish;
using Content.Shared._MC.Xeno.Abilities.Wraith.Recall;
using Content.Shared._RMC14.Actions;
using Content.Shared._RMC14.Movement;
using Content.Shared.Actions;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.IntegrationTests._MC.Xeno;

[TestFixture]
public sealed class MCXenoBanishTest
{
    /// <summary>
    /// Checks that predicting Banish and recalling a barricade leaves exactly one anchor on both peers.
    /// </summary>
    [Test]
    public async Task BanishAndRecallRestoreBarricadeAnchor()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            Connected = true,
            NoLoadTestPrototypes = true,
        });
        var (server, client) = pair;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var maps = server.System<SharedMapSystem>();
        var session = server.PlayerMan.Sessions.Single();
        var previous = session.AttachedEntity;
        EntityUid wraith = default;
        EntityUid barricade = default;
        MapId banishMap = default;

        await server.WaitPost(() =>
        {
            wraith = server.EntMan.SpawnAttachedTo("MCXenoWraith", map.GridCoords);
            barricade = server.EntMan.SpawnAttachedTo("MCBarricadeMetal", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            server.PlayerMan.SetAttachedEntity(session, wraith);
        });
        await pair.RunTicksSync(10);

        var caster = pair.ToClientUid(wraith);
        var target = pair.ToClientUid(barricade);
        var actions = client.System<SharedRMCActionsSystem>();
        var lag = client.System<SharedRMCLagCompensationSystem>();
        await client.WaitAssertion(() =>
        {
            Assert.That(client.EntMan.GetComponent<TransformComponent>(target).Anchored, Is.True);
            var banish = actions.GetActionsWithEvent<MCXenoBanishActionEvent>(caster).Single();
            client.EntMan.RaisePredictiveEvent(new RequestPerformActionEvent(
                client.EntMan.GetNetEntity(banish.Owner),
                client.EntMan.GetNetEntity(target),
                lag.GetLastRealTick(null)));
        });
        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            var transform = server.EntMan.GetComponent<TransformComponent>(barricade);
            banishMap = transform.MapID;
            Assert.That(banishMap, Is.Not.EqualTo(map.MapId));
            Assert.That(transform.Anchored, Is.False);
            Assert.That(maps.GetAnchoredEntities(map.Grid, map.GridCoords), Does.Not.Contain(barricade));
        });
        await client.WaitPost(() =>
        {
            var recall = actions.GetActionsWithEvent<MCXenoRecallActionEvent>(caster).Single();
            client.EntMan.RaisePredictiveEvent(new RequestPerformActionEvent(
                client.EntMan.GetNetEntity(recall.Owner),
                lag.GetLastRealTick(null)));
        });
        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.GetComponent<TransformComponent>(barricade).Anchored, Is.True);
            var anchors = maps.GetAnchoredEntities(map.Grid, map.GridCoords);
            Assert.That(anchors.Count(uid => uid == barricade), Is.EqualTo(1));
        });
        await client.WaitAssertion(() =>
        {
            var grid = client.EntMan.GetComponent<MapGridComponent>(map.CGridUid);
            var anchors = client.System<SharedMapSystem>().GetAnchoredEntities((map.CGridUid, grid), map.CGridCoords);
            Assert.That(client.EntMan.GetComponent<TransformComponent>(target).Anchored, Is.True);
            Assert.That(anchors.Count(uid => uid == target), Is.EqualTo(1));
        });

        await server.WaitPost(() =>
        {
            server.PlayerMan.SetAttachedEntity(session, previous);
            maps.DeleteMap(banishMap);
            maps.DeleteMap(map.MapId);
        });
        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// Checks that expiration returns the Wraith to its exact position without snapping it to a tile.
    /// </summary>
    [Test]
    public async Task SelfBanishExpiresWithoutAnchoringWraith()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            Connected = true,
            NoLoadTestPrototypes = true,
        });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var origin = map.GridCoords.Offset(new Vector2(0.25f, 0.75f));
        EntityUid wraith = default;
        MapId banishMap = default;
        var duration = 0f;

        await server.WaitAssertion(() =>
        {
            wraith = server.EntMan.SpawnAttachedTo("MCXenoWraith", origin);
            var ability = server.EntMan.GetComponent<MCXenoBanishComponent>(wraith);
            duration = (float)ability.Duration.TotalSeconds;
            var banish = server.System<SharedRMCActionsSystem>()
                .GetActionsWithEvent<MCXenoBanishActionEvent>(wraith).Single();
            var actions = server.System<SharedActionsSystem>();
            actions.SetEventTarget(banish, wraith);
            actions.PerformAction(wraith, banish);
            banishMap = server.EntMan.GetComponent<TransformComponent>(wraith).MapID;
            Assert.That(banishMap, Is.Not.EqualTo(map.MapId));
        });

        await pair.RunTicksSync(pair.SecondsToTicks(duration) + 1);
        await server.WaitAssertion(() =>
        {
            var transform = server.EntMan.GetComponent<TransformComponent>(wraith);
            Assert.That(transform.Coordinates, Is.EqualTo(origin));
            Assert.That(transform.Anchored, Is.False);
            Assert.That(server.EntMan.GetComponent<MCXenoBanishComponent>(wraith).Target, Is.Null);
            Assert.That(server.EntMan.HasComponent<MCXenoBanishedComponent>(wraith), Is.False);
            var maps = server.System<SharedMapSystem>();
            maps.DeleteMap(banishMap);
            maps.DeleteMap(map.MapId);
        });
        await pair.CleanReturnAsync();
    }
}
