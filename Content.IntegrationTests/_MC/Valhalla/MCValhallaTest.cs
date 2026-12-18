using System.Numerics;
using Content.Client._MC.Valhalla;
using Content.Server._MC.Xeno.Hive;
using Content.Server.GameTicking;
using Content.Shared._MC.Valhalla;
using Content.Shared._MC.Xeno.Hud;
using Content.Shared._MC.Vehicle.Grid.Components;
using Content.Shared._RMC14.Vendors;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.Roles;
using Content.Shared.UserInterface;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests._MC.Valhalla;

[TestFixture]
public sealed class MCValhallaTest
{
    private static readonly ProtoId<JobPrototype> Corpsman = "MCSquadCorpsman";
    private static readonly EntProtoId Runner = "MCXenoRunner";
    private static readonly EntProtoId Railgun = "MCWeaponRifleRailgun";
    private static readonly EntProtoId Tank = "MCVehicleTankSom";

    [Test]
    public async Task ValhallaRoundVendsEquipmentAndSwitchesPlayableRoles()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            DummyTicker = false,
            Connected = true,
            Destructive = true,
            Map = "MCValhalla",
        });
        var (server, client) = pair;
        var session = pair.Player!;
        EntityUid console = default;
        EntityUid requisition = default;
        EntityUid vehicleVendor = default;
        EntityUid marine = default;
        await server.WaitAssertion(() =>
        {
            var ticker = server.System<GameTicker>();
            var consoles = server.EntMan.AllEntityQueryEnumerator<MCValhallaConsoleComponent, TransformComponent>();
            Assert.That(consoles.MoveNext(out console, out _, out var transform), Is.True);
            Assert.That(transform!.MapID, Is.EqualTo(ticker.DefaultMap));
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            var vendors = server.EntMan.AllEntityQueryEnumerator<CMAutomatedVendorComponent, MetaDataComponent>();
            var trainingVendors = 0;
            while (vendors.MoveNext(out var uid, out var vendor, out var metadata))
            {
                var prototype = metadata.EntityPrototype?.ID;
                if (prototype?.StartsWith("MCValhalla", StringComparison.Ordinal) != true)
                    continue;

                trainingVendors++;
                if (prototype == "MCValhallaRequisitionVendor")
                    requisition = uid;
                if (prototype == "MCValhallaVehicleVendor")
                    vehicleVendor = uid;

                foreach (var section in vendor.Sections)
                {
                    foreach (var entry in section.Entries)
                    {
                        var isAvailable = prototypes.TryIndex(entry.Id, out var product) && !product.Abstract;
                        Assert.That(isAvailable, Is.True, entry.Id.Id);
                        Assert.That(entry.Amount, Is.Null);
                        Assert.That(entry.Points, Is.Null);
                    }
                }
            }

            Assert.That(trainingVendors, Is.EqualTo(4));

            Assert.That(session.AttachedEntity, Is.Not.Null);
            marine = session.AttachedEntity!.Value;
            Assert.That(server.System<MCXenoHudVisorSystem>().IsWearingVisor(marine), Is.True);
            var interaction = server.System<ActivatableUISystem>();
            Assert.That(interaction.InteractUI(marine, requisition), Is.True);
            Assert.That(interaction.InteractUI(marine, console), Is.True);
        });
        await pair.RunTicksSync(10);

        var key = MCValhallaConsoleUi.Key;
        await client.WaitAssertion(() =>
        {
            var ui = client.System<SharedUserInterfaceSystem>();
            var localConsole = pair.ToClientUid(console);
            Assert.That(ui.TryGetOpenUi<MCValhallaConsoleBui>(localConsole, key, out _), Is.True);
            ui.ClientSendUiMessage(localConsole, key, new MCValhallaSpawnXenoMessage(Runner, control: false));
            for (var purchase = 0; purchase < 2; purchase++)
            {
                ui.ClientSendUiMessage(pair.ToClientUid(requisition), CMAutomatedVendorUI.Key,
                    new CMVendorVendBuiMsg(0, 0, []));
            }
        });
        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            var target = EntityUid.Invalid;
            var xenos = server.EntMan.AllEntityQueryEnumerator<XenoComponent, MetaDataComponent>();
            while (xenos.MoveNext(out var uid, out _, out var metadata))
            {
                if (metadata.EntityPrototype?.ID != Runner.Id)
                    continue;

                target = uid;
                break;
            }

            Assert.That(target.IsValid(), Is.True);
            Assert.That(server.System<MCXenoHiveSystem>().TryGetHive(target, out _), Is.True);
            Assert.That(session.AttachedEntity, Is.EqualTo(marine));

            var railguns = 0;
            var entities = server.EntMan.AllEntityQueryEnumerator<MetaDataComponent>();
            while (entities.MoveNext(out _, out var metadata))
            {
                if (metadata.EntityPrototype?.ID == Railgun.Id)
                    railguns++;
            }

            Assert.That(railguns, Is.EqualTo(2));
        });

        await client.WaitPost(() =>
            client.System<SharedUserInterfaceSystem>().ClientSendUiMessage(
                pair.ToClientUid(console), key, new MCValhallaSpawnMarineMessage(Corpsman, control: true)));
        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            Assert.That(session.AttachedEntity, Is.Not.Null.And.Not.EqualTo(marine));
            var corpsman = session.AttachedEntity!.Value;
            Assert.That(server.System<MCXenoHudVisorSystem>().IsWearingVisor(corpsman), Is.True);
            Assert.That(server.System<ActivatableUISystem>().InteractUI(corpsman, console), Is.True);
        });
        await pair.RunTicksSync(10);

        await client.WaitPost(() =>
            client.System<SharedUserInterfaceSystem>().ClientSendUiMessage(
                pair.ToClientUid(console), key, new MCValhallaSpawnXenoMessage(Runner, control: true)));
        await pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            Assert.That(session.AttachedEntity, Is.Not.Null);
            var xeno = session.AttachedEntity!.Value;
            Assert.That(server.EntMan.GetComponent<MetaDataComponent>(xeno).EntityPrototype?.ID, Is.EqualTo(Runner.Id));
            Assert.That(server.System<MCXenoHiveSystem>().TryGetHive(xeno, out _), Is.True);
            Assert.That(server.System<ActivatableUISystem>().InteractUI(xeno, console), Is.True);

            var transform = server.EntMan.GetComponent<TransformComponent>(vehicleVendor);
            var position = transform.Coordinates.Offset(new Vector2(0, -3));
            var tank = server.EntMan.SpawnAtPosition(Tank, position);
            Assert.That(server.EntMan.GetComponent<MCVehicleComponent>(tank).GridUid, Is.Not.Null);
        });

        await pair.CleanReturnAsync();
    }
}
