using System.Collections.Generic;
using System.Linq;
using Content.Server.Storage.Components;
using Content.Shared._MC.ASRS;
using Content.Shared._MC.ASRS.Components;
using Content.Shared._MC.ASRS.Systems;
using Content.Shared._RMC14.Vendors;
using Content.Shared.Storage;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests._MC.Artillery;

public sealed class MCArtillerySupplyTest
{
    /// <summary>
    /// Checks actual ASRS crate contents, rocket quantities and weapon rack inventories.
    /// </summary>
    [Test]
    public async Task ArtilleryOrdersAndVendorKitsIncludeAdvertisedAmmunition()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorOffice");
        var entities = server.EntMan;
        await server.WaitAssertion(() =>
        {
            var console = entities.SpawnEntity("MCASRSConsole", map.GridCoords);
            var drops = server.System<MCASRSDropSystem>();
            var entries = entities.GetComponent<MCASRSConsoleComponent>(console).CachedEntries;
            var products = new (string Id, int Cost, int Quantity)[]
            {
                ("MCMortarKit", 250, 1),
                ("MCMortarDouble", 250, 1),
                ("MCMortarKnee", 50, 1),
                ("MCMortarKneeHE", 5, 2),
                ("MCHowitzer", 500, 1),
                ("MCHowitzerHE", 30, 1),
                ("MCHowitzerIncendiary", 30, 1),
                ("MCHowitzerWP", 45, 1),
                ("MCHowitzerTanglefoot", 45, 1),
                ("MCMLRS", 450, 1),
                ("MCMLRSCase", 40, 1),
                ("MCMLRSCaseGas", 50, 1),
                ("MCMLRSCaseTangle", 50, 1),
            };

            string Prototype(EntityUid uid) => entities.GetComponent<MetaDataComponent>(uid).EntityPrototype.ID;

            foreach (var (id, cost, quantity) in products)
            {
                var index = entries.FindIndex(e => e.Entities.Count == quantity && e.Entities.All(item => item == id));
                Assert.That(index, Is.GreaterThanOrEqualTo(0), id);
                var order = MCASRSRequest.Create("Marine", "Artillery", new Dictionary<int, int> { [index] = 1 },
                    entries, drops.CrateCapacity);
                Assert.That(order, Is.Not.Null, id);
                Assert.That(order.TotalCost, Is.EqualTo(cost), id);
                drops.Drop(order, map.GridCoords);
                var crate = entities.AllEntities<MCASRSDroppedComponent>().Single().Owner;
                var contents = entities.GetComponent<EntityStorageComponent>(crate).Contents.ContainedEntities;
                Assert.That(contents.Select(Prototype), Is.EquivalentTo(Enumerable.Repeat(id, quantity)));
                if (id.StartsWith("MCMLRSCase", StringComparison.Ordinal))
                {
                    var ammo = entities.GetComponent<StorageComponent>(contents.Single()).Container.ContainedEntities;
                    var expected = Enumerable.Repeat(id.Replace("Case", "Rocket"), 16);
                    Assert.That(ammo.Select(Prototype), Is.EquivalentTo(expected));
                }

                entities.DeleteEntity(crate);
            }

            foreach (var id in new[] { "MCMachineVendingWeapon", "MCMachineVendingWeaponCrash" })
            {
                var rack = entities.SpawnEntity(id, map.GridCoords);
                var stock = entities.GetComponent<CMAutomatedVendorComponent>(rack).Sections.SelectMany(s => s.Entries);
                Assert.That(stock.Single(e => e.Id == "MCMortarKnee").Amount, Is.EqualTo(4));
                Assert.That(stock.Single(e => e.Id == "MCMortarKneeHE").Amount, Is.EqualTo(40));
                entities.DeleteEntity(rack);
            }

            var nexus = entities.SpawnEntity("MCMachineVendingNexusEngineer", map.GridCoords);
            var kits = entities.GetComponent<CMAutomatedVendorComponent>(nexus).Sections.SelectMany(s => s.Entries);
            foreach (var (id, gun, round, count) in new[]
                     {
                         ("MCCrateMortarKit", "MCMortarKit", "MCMortarShellHE", 8),
                         ("MCCrateHowitzerKit", "MCHowitzer", "MCHowitzerHE", 10),
                         ("MCCrateMLRSKit", "MCMLRS", "MCMLRSRocket", 16),
                     })
            {
                Assert.That(kits.Single(e => e.Id == id).Points, Is.EqualTo(45));
                var crate = entities.SpawnEntity(id, map.GridCoords);
                var contents = entities.GetComponent<EntityStorageComponent>(crate).Contents.ContainedEntities;
                Assert.That(contents.Select(Prototype), Does.Contain(gun));
                Assert.That(contents.Select(Prototype).Count(item => item == round), Is.EqualTo(count));
                entities.DeleteEntity(crate);
            }

            entities.DeleteEntity(map.MapUid);
        });
        await pair.CleanReturnAsync();
    }
}
