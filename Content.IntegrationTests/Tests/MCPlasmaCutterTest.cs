using Content.Shared._MC.Power.Battery;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Tag;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests;

[TestFixture]
public sealed class MCPlasmaCutterTest
{
    private static readonly ProtoId<TagPrototype> InstantDoAfters = "InstantDoAfters";
    private static readonly EntProtoId Human = "MobHuman";
    private static readonly EntProtoId Cutter = "MCPlasmaCutter";
    private static readonly EntProtoId ProtectedWall = "MCWallBigCaveInvincible";
    private static readonly EntProtoId CuttableWall = "MCWallBigCavePlasmaCuttable";

    [Test]
    public async Task OnlyPoweredCutterOpensOptedInWallAndSpendsChargeOnce()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { NoLoadTestPrototypes = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var entities = server.EntMan;
        var interaction = server.System<SharedInteractionSystem>();
        var battery = server.System<MCBatterySystem>();

        await server.WaitAssertion(() =>
        {
            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var cuttablePosition = new EntityCoordinates(map.Grid, 1.5f, 0.5f);
            var protectedPosition = new EntityCoordinates(map.Grid, -0.5f, 0.5f);
            var user = entities.SpawnAttachedTo(Human, origin);
            var cutter = entities.SpawnAttachedTo(Cutter, origin);
            var cuttable = entities.SpawnAttachedTo(CuttableWall, cuttablePosition);
            var protectedWall = entities.SpawnAttachedTo(ProtectedWall, protectedPosition);
            server.System<TagSystem>().AddTag(user, InstantDoAfters);
            Assert.That(server.System<SharedHandsSystem>().TryPickup(user, cutter), Is.True);

            var initialCharge = battery.GetCharge(cutter);
            Assert.That(interaction.InteractUsing(user, cutter, cuttable, cuttablePosition), Is.True);
            Assert.That(entities.IsQueuedForDeletion(cuttable), Is.False);
            Assert.That(battery.GetCharge(cutter), Is.EqualTo(initialCharge));

            Assert.That(server.System<ItemToggleSystem>().TryActivate(cutter), Is.True);
            interaction.InteractUsing(user, cutter, protectedWall, protectedPosition);
            Assert.That(entities.IsQueuedForDeletion(protectedWall), Is.False);
            Assert.That(battery.GetCharge(cutter), Is.EqualTo(initialCharge));

            Assert.That(interaction.InteractUsing(user, cutter, cuttable, cuttablePosition), Is.True);
            Assert.That(entities.IsQueuedForDeletion(cuttable), Is.True);
            var remainingCharge = battery.GetCharge(cutter);
            Assert.That(remainingCharge, Is.LessThan(initialCharge));

            interaction.InteractUsing(user, cutter, cuttable, cuttablePosition);
            Assert.That(battery.GetCharge(cutter), Is.EqualTo(remainingCharge));
        });

        await pair.CleanReturnAsync();
    }
}
