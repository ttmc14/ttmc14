using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Server._RMC14.Emote;
using Content.Shared._MC.Damage;
using Content.Shared._MC.Xeno.Abilities.General.AcidSpray;
using Content.Shared._RMC14.Actions;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Effects;
using Content.Shared.Gravity;
using Content.Shared.StepTrigger.Components;
using Content.Shared.StepTrigger.Systems;
using Content.Shared.Stunnable;
using Robust.Shared.Audio.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests;

[TestFixture]
public sealed class MCXenoAcidSprayTest
{
    private const float WaveTravelSeconds = 0.3f;
    private const float WaitPastStunSeconds = 2.2f;
    private const int ExpectedPraetorianImpactBurn = 47;
    private const int ExpectedPraetorianResidualBurn = 16;
    private const float ExpectedArmoredBarricadeBurn = 41.4f;

    private const string TestPrototypes = """
        - type: entity
          parent: MCRazorwireDeployed
          id: MCTestDurableRazorwire
          components:
          - type: Destructible
            thresholds: []

        - type: entity
          parent: MCXenoAcidSprayPraetorian
          id: MCTestResidualAcidPool
          components:
          - type: StepTrigger
            active: false

        - type: entity
          parent: MCMobHuman
          id: MCTestGridBoundMarine
          components:
          - type: Transform
            gridTraversal: false
        """;

    [Test]
    public async Task SprayTravelsAlongBarricadesAndHitsCharactersAndCrossingEdges()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            NoLoadTestPrototypes = true,
        });

        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var maps = server.System<SharedMapSystem>();
        var transforms = server.System<SharedTransformSystem>();
        var actions = server.System<SharedActionsSystem>();
        var xenoActions = server.System<SharedRMCActionsSystem>();
        var damage = server.System<MCDamageableSystem>();
        var spray = server.System<MCXenoAcidSpraySystem>();
        var casterTile = Vector2i.Zero;
        var firstTile = casterTile + Vector2i.Right;
        var secondTile = firstTile + Vector2i.Right;
        var barricadeTile = secondTile + Vector2i.Right;
        var victimTile = barricadeTile + Vector2i.Right;
        EntityUid victim = default;
        EntityUid covered = default;
        EntityUid barricade = default;
        EntityUid parallelBarricade = default;
        EntityUid oppositeBarricade = default;
        EntityUid firstPool = default;
        TimeSpan firstPoolTick = default;
        EntityUid caster = default;
        Entity<ActionComponent> action = default;
        EntityUid? previousAttachment = null;

        await server.WaitAssertion(() =>
        {
            foreach (var tile in new[] { firstTile, secondTile, barricadeTile, victimTile })
                maps.SetTile(map.Grid, tile, map.Tile.Tile);

            caster = entities.SpawnEntity("MCXenoPraetorian", TileCenter(casterTile));
            covered = entities.SpawnEntity("MCMobHuman", TileCenter(firstTile));
            parallelBarricade = entities.SpawnEntity("MCBarricadeMetal", TileCenter(firstTile));
            oppositeBarricade = entities.SpawnEntity("MCBarricadeMetal", TileCenter(secondTile));
            transforms.SetLocalRotation(oppositeBarricade, Direction.North.ToAngle());
            barricade = entities.SpawnEntity("MCBarricadeMetal", TileCenter(barricadeTile));
            victim = entities.SpawnEntity("MCMobHuman", TileCenter(victimTile));
            action = xenoActions.GetActionsWithEvent<MCXenoAcidSprayActionEvent>(caster).Single();
            var cast = (MCXenoAcidSprayActionEvent) actions.GetEvent(action)!;
            cast.Target = TileCenter(victimTile);
            var ability = entities.GetComponent<MCXenoAcidSprayComponent>(caster);
            var preview = new List<TileRef>();

            var turnTile = firstTile + Vector2i.Up;
            var diagonalTarget = secondTile + Vector2i.Up;
            maps.SetTile(map.Grid, turnTile, map.Tile.Tile);
            maps.SetTile(map.Grid, diagonalTarget, map.Tile.Tile);
            transforms.SetLocalRotation(parallelBarricade, Direction.East.ToAngle());
            spray.CollectPreviewTiles((caster, ability), TileCenter(diagonalTarget), preview);
            Assert.That(preview.Select(tile => tile.GridIndices),
                Is.EqualTo(new[] { firstTile, turnTile, diagonalTarget }));
            transforms.SetLocalRotation(parallelBarricade, Direction.South.ToAngle());

            transforms.SetLocalRotation(barricade, Direction.East.ToAngle());
            spray.CollectPreviewTiles((caster, ability), cast.Target, preview);
            Assert.That(preview.Select(tile => tile.GridIndices),
                Is.EqualTo(new[] { firstTile, secondTile, barricadeTile }));

            transforms.SetLocalRotation(barricade, Direction.West.ToAngle());
            transforms.SetLocalRotation(map.Grid, Direction.North.ToAngle());
            spray.CollectPreviewTiles((caster, ability), cast.Target, preview);
            Assert.That(preview.Select(tile => tile.GridIndices),
                Is.EqualTo(new[] { firstTile, secondTile }));

            var session = server.PlayerMan.Sessions.Single();
            previousAttachment = session.AttachedEntity;
            server.PlayerMan.SetAttachedEntity(session, caster);
        });

        await pair.RunSeconds(WaveTravelSeconds);
        await server.WaitAssertion(() =>
        {
            actions.PerformAction(caster, action);
            Assert.That(actions.GetEvent(action)?.Handled, Is.True);
        });

        await pair.RunSeconds(WaveTravelSeconds);
        await server.WaitAssertion(() =>
        {
            firstPool = GetPool(firstTile);
            firstPoolTick = entities.GetComponent<MCXenoAcidSprayPoolComponent>(firstPool).NextTick;
            var secondPool = GetPool(secondTile);
            Assert.That(damage.GetBurnLoss(covered), Is.EqualTo(ExpectedPraetorianImpactBurn));
            Assert.That(entities.HasComponent<StunnedComponent>(covered), Is.True);
            AssertScreamed(covered);

            StepInto(firstPool);
            Assert.That(damage.GetBurnLoss(victim), Is.EqualTo(ExpectedPraetorianImpactBurn));
            Assert.That(entities.HasComponent<StunnedComponent>(victim), Is.True);
            AssertScreamed(victim);

            StepInto(secondPool);
            Assert.That(damage.GetBurnLoss(victim), Is.EqualTo(ExpectedPraetorianImpactBurn));
        });

        await pair.RunSeconds(WaveTravelSeconds);
        var clientBarricade = pair.ToClientUid(barricade);
        await pair.Client.WaitAssertion(() =>
            Assert.That(pair.Client.EntMan.HasComponent<ColorFlashEffectComponent>(clientBarricade), Is.True));
        await server.WaitAssertion(() =>
            Assert.That(entities.EntityQuery<AudioComponent>().Select(audio => audio.FileName)
                .Any(file => file.Contains("acid_sizzle", StringComparison.Ordinal)), Is.True));

        await pair.RunSeconds(WaitPastStunSeconds - WaveTravelSeconds);
        await server.WaitAssertion(() =>
        {
            Assert.That(damage.GetBurnLoss(barricade), Is.EqualTo(ExpectedArmoredBarricadeBurn).Within(0.01f));
            Assert.That(entities.GetComponent<MCXenoAcidSprayPoolComponent>(firstPool).NextTick,
                Is.GreaterThan(firstPoolTick));
            Assert.That(damage.GetBurnLoss(parallelBarricade), Is.Zero);
            Assert.That(damage.GetBurnLoss(oppositeBarricade), Is.Zero);
            Assert.That(maps.GetAnchoredEntities(map.Grid, TileCenter(barricadeTile))
                .Any(uid => entities.HasComponent<MCXenoAcidSprayPoolComponent>(uid)), Is.False);
            Assert.That(entities.HasComponent<StunnedComponent>(victim), Is.False);
            StepInto(firstPool);
            Assert.That(damage.GetBurnLoss(victim),
                Is.EqualTo(ExpectedPraetorianImpactBurn + ExpectedPraetorianResidualBurn));
            Assert.That(entities.HasComponent<StunnedComponent>(victim), Is.False);
        });

        await server.WaitPost(() =>
        {
            server.PlayerMan.SetAttachedEntity(server.PlayerMan.Sessions.Single(), previousAttachment);
            maps.DeleteMap(map.MapId);
        });
        await pair.CleanReturnAsync();

        EntityCoordinates TileCenter(Vector2i indices) => maps.GridTileToLocal(map.Grid, map.Grid.Comp, indices);

        EntityUid GetPool(Vector2i indices) =>
            maps.GetAnchoredEntities(map.Grid, TileCenter(indices))
                .Single(uid => entities.HasComponent<MCXenoAcidSprayPoolComponent>(uid));

        void AssertScreamed(EntityUid target)
        {
            var emotes = entities.GetComponent<RecentlyEmotedComponent>(target).Emotes;
            Assert.That(emotes.ContainsKey("Scream"), Is.True);
        }

        void StepInto(EntityUid pool)
        {
            var step = new StepTriggeredOnEvent(pool, victim);
            entities.EventBus.RaiseLocalEvent(pool, ref step);
        }
    }

    [Test]
    public async Task AcidPoolTriggersOnTileEntryAfterOverlappingFromTheAdjacentTile()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { NoLoadTestPrototypes = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var maps = server.System<SharedMapSystem>();
        var transforms = server.System<SharedTransformSystem>();
        var damage = server.System<MCDamageableSystem>();
        var adjacentTile = Vector2i.Right;
        var center = maps.GridTileToLocal(map.Grid, map.Grid.Comp, Vector2i.Zero);
        const float outsideEdge = 1.05f;
        EntityUid victim = default;
        EntityUid pool = default;

        await server.WaitAssertion(() =>
        {
            maps.SetTile(map.Grid, adjacentTile, map.Tile.Tile);
            entities.GetComponent<GravityComponent>(map.Grid).EnabledVV = true;
            pool = entities.SpawnEntity("MCXenoAcidSprayPraetorian", center);
            victim = entities.SpawnEntity("MCMobHuman", new EntityCoordinates(map.Grid, outsideEdge, center.Y));
        });

        await pair.RunTicksSync(5);
        await server.WaitAssertion(() =>
        {
            var trigger = entities.GetComponent<StepTriggerComponent>(pool);
            Assert.That(trigger.Colliding, Does.Contain(victim));
            Assert.That(trigger.CurrentlySteppedOn, Does.Not.Contain(victim));
            Assert.That(damage.GetBurnLoss(victim), Is.Zero);
            transforms.SetLocalPosition(victim, center.Position);
        });

        await pair.RunTicksSync(5);
        await server.WaitAssertion(() =>
        {
            Assert.That(damage.GetBurnLoss(victim), Is.EqualTo(ExpectedPraetorianResidualBurn));
            var emotes = entities.GetComponent<RecentlyEmotedComponent>(victim).Emotes;
            Assert.That(emotes.ContainsKey("Scream"), Is.True);
            transforms.SetLocalPosition(victim, new Vector2(outsideEdge, center.Y));
        });

        await pair.RunTicksSync(5);
        await server.WaitAssertion(() =>
        {
            var trigger = entities.GetComponent<StepTriggerComponent>(pool);
            Assert.That(trigger.Colliding, Does.Contain(victim));
            Assert.That(trigger.CurrentlySteppedOn, Does.Not.Contain(victim));
        });

        await server.WaitPost(() => maps.DeleteMap(map.MapId));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ResidualAcidStaysOnItsOwnGridWhenGridsOverlap()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { NoLoadTestPrototypes = true });
        await pair.LoadPrototypes([TestPrototypes]);
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var maps = server.System<SharedMapSystem>();
        var transforms = server.System<SharedTransformSystem>();
        var damage = server.System<MCDamageableSystem>();
        EntityUid victim = default;

        await server.WaitAssertion(() =>
        {
            var overlappingGrid = server.MapMan.CreateGridEntity(map.MapId);
            maps.SetTile(overlappingGrid, Vector2i.Zero, map.Tile.Tile);
            var center = maps.GridTileToLocal(map.Grid, map.Grid.Comp, Vector2i.Zero);
            Assert.That(server.MapMan.TryFindGridAt(transforms.ToMapCoordinates(center), out var firstGrid, out _),
                Is.True);
            // Put the acid on the grid that a world-space lookup would skip.
            var poolGrid = firstGrid == map.Grid.Owner ? overlappingGrid : map.Grid;
            var poolCenter = maps.GridTileToLocal(poolGrid, poolGrid.Comp, Vector2i.Zero);
            victim = entities.SpawnEntity("MCTestGridBoundMarine", poolCenter);
            var pool = entities.SpawnEntity("MCTestResidualAcidPool", poolCenter);
            Assert.That(entities.GetComponent<TransformComponent>(victim).GridUid, Is.EqualTo(poolGrid.Owner));
            Assert.That(entities.GetComponent<TransformComponent>(pool).GridUid, Is.EqualTo(poolGrid.Owner));
        });

        await pair.RunTicksSync(5);
        await server.WaitAssertion(() =>
            Assert.That(damage.GetBurnLoss(victim), Is.EqualTo(ExpectedPraetorianResidualBurn)));

        await server.WaitPost(() => maps.DeleteMap(map.MapId));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RazorwireTakesSplatDamageOnlyWhenTheWaveCreatesAPool()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { NoLoadTestPrototypes = true });
        await pair.LoadPrototypes([TestPrototypes]);

        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var maps = server.System<SharedMapSystem>();
        var transforms = server.System<SharedTransformSystem>();
        var actions = server.System<SharedActionsSystem>();
        var xenoActions = server.System<SharedRMCActionsSystem>();
        var damage = server.System<MCDamageableSystem>();
        var dryTile = Vector2i.Right;
        var wetTile = dryTile + Vector2i.Right;
        var blockedTile = wetTile + Vector2i.Right;
        var behindTile = blockedTile + Vector2i.Right;
        var residualTile = Vector2i.Left;
        EntityUid dryWire = default;
        EntityUid wetWire = default;
        EntityUid beforeBlocker = default;
        EntityUid afterBlocker = default;
        EntityUid behindWire = default;
        EntityUid existingPool = default;
        EntityUid residualVictim = default;

        await server.WaitAssertion(() =>
        {
            foreach (var tile in new[] { dryTile, wetTile, blockedTile, behindTile, residualTile })
                maps.SetTile(map.Grid, tile, map.Tile.Tile);

            residualVictim = entities.SpawnEntity("MCMobHuman", TileCenter(residualTile));
            entities.SpawnEntity("MCTestResidualAcidPool", TileCenter(residualTile));
            dryWire = SpawnRazorwire(dryTile);
            wetWire = SpawnRazorwire(wetTile);
            existingPool = entities.SpawnEntity("MCXenoAcidSprayPraetorian", TileCenter(wetTile));

            beforeBlocker = SpawnRazorwire(blockedTile);
            var barricade = entities.SpawnEntity("MCBarricadeMetal", TileCenter(blockedTile));
            transforms.SetLocalRotation(barricade, Direction.West.ToAngle());
            afterBlocker = SpawnRazorwire(blockedTile);
            behindWire = SpawnRazorwire(behindTile);

            var caster = entities.SpawnEntity("MCXenoPraetorian", TileCenter(Vector2i.Zero));
            var action = xenoActions.GetActionsWithEvent<MCXenoAcidSprayActionEvent>(caster).Single();
            var cast = (MCXenoAcidSprayActionEvent) actions.GetEvent(action)!;
            cast.Target = TileCenter(behindTile);
            actions.PerformAction(caster, action);
            Assert.That(cast.Handled, Is.True);
        });

        await pair.RunSeconds(WaveTravelSeconds + WaveTravelSeconds);
        await server.WaitAssertion(() =>
        {
            var waveDamage = damage.GetBurnLoss(wetWire);
            Assert.That(waveDamage, Is.Positive);
            Assert.That(damage.GetBurnLoss(dryWire), Is.EqualTo(waveDamage + waveDamage));
            Assert.That(damage.GetBurnLoss(beforeBlocker), Is.EqualTo(waveDamage));
            Assert.That(damage.GetBurnLoss(afterBlocker), Is.Zero);
            Assert.That(damage.GetBurnLoss(behindWire), Is.Zero);
            Assert.That(GetPools(wetTile), Is.EqualTo(new[] { existingPool }));
            Assert.That(GetPools(dryTile).Count(), Is.EqualTo(1));
            Assert.That(GetPools(blockedTile), Is.Empty);
            Assert.That(damage.GetBurnLoss(residualVictim), Is.EqualTo(ExpectedPraetorianResidualBurn));
        });

        await server.WaitPost(() => maps.DeleteMap(map.MapId));
        await pair.CleanReturnAsync();

        EntityCoordinates TileCenter(Vector2i indices) => maps.GridTileToLocal(map.Grid, map.Grid.Comp, indices);

        EntityUid SpawnRazorwire(Vector2i indices) =>
            entities.SpawnEntity("MCTestDurableRazorwire", TileCenter(indices));

        IEnumerable<EntityUid> GetPools(Vector2i indices) => maps.GetAnchoredEntities(map.Grid, indices)
            .Where(uid => entities.HasComponent<MCXenoAcidSprayPoolComponent>(uid));
    }
}
