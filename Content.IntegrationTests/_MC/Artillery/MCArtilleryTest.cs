using Content.Shared._MC.Weapons.Ordnance;
using Content.Shared._MC.Weapons.Range.Effects;
using Content.Shared._RMC14.Mortar;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests._MC.Artillery;

public sealed class MCArtilleryTest
{
    [Test]
    public async Task LaunchersAcceptOnlyMatchingRoundsAndHaveFlightEffects()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });

        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorOffice");
        await server.WaitAssertion(() =>
        {
            var entities = server.EntMan;
            var weapons = new (string Id, int Capacity, int Salvo)[]
            {
                ("MCMortarKit", 0, 1),
                ("MCMortarDouble", 2, 2),
                ("MCMortarKnee", 1, 1),
                ("MCHowitzer", 1, 1),
                ("MCMLRS", 32, 16),
            };
            var rounds = new (string Id, string[] Weapons)[]
            {
                ("MCMortarShellHE", ["MCMortarKit", "MCMortarDouble"]),
                ("MCMortarShellIncendiary", ["MCMortarKit", "MCMortarDouble"]),
                ("MCMortarShellSmoke", ["MCMortarKit", "MCMortarDouble"]),
                ("MCMortarShellTanglefoot", ["MCMortarKit", "MCMortarDouble"]),
                ("MCMortarShellFlare", ["MCMortarKit", "MCMortarDouble", "MCMortarKnee", "MCHowitzer"]),
                ("MCMortarKneeHE", ["MCMortarKnee"]),
                ("MCHowitzerHE", ["MCHowitzer"]),
                ("MCHowitzerIncendiary", ["MCHowitzer"]),
                ("MCHowitzerWP", ["MCHowitzer"]),
                ("MCHowitzerTanglefoot", ["MCHowitzer"]),
                ("MCMLRSRocket", ["MCMLRS"]),
                ("MCMLRSRocketGas", ["MCMLRS"]),
                ("MCMLRSRocketTangle", ["MCMLRS"]),
            };

            foreach (var (id, capacity, salvo) in weapons)
            {
                var weapon = entities.SpawnEntity(id, map.GridCoords);
                var mortar = entities.GetComponent<MortarComponent>(weapon);
                Assert.That(mortar.Capacity, Is.EqualTo(capacity), id);
                Assert.That(mortar.SalvoSize, Is.EqualTo(salvo), id);
                Assert.That(entities.HasComponent<MCParticleOnDischargeComponent>(weapon), Is.True, id);
                Assert.That(SharedMortarSystem.AcceptsShell(mortar.Caliber, MortarCaliber.Legacy), Is.False);

                foreach (var (ammo, compatible) in rounds)
                {
                    var round = entities.SpawnEntity(ammo, map.GridCoords);
                    var shell = entities.GetComponent<MortarShellComponent>(round);
                    Assert.That(SharedMortarSystem.AcceptsShell(mortar.Caliber, shell.Caliber),
                        Is.EqualTo(Array.IndexOf(compatible, id) >= 0), $"{id} / {ammo}");
                    Assert.That(entities.HasComponent<MCParticleOnApproachComponent>(round), Is.True, ammo);
                    Assert.That(shell.FlightSpeed, Is.Positive, ammo);
                    entities.DeleteEntity(round);
                }

                entities.DeleteEntity(weapon);
            }

            entities.DeleteEntity(map.MapUid);
        });
        await pair.CleanReturnAsync();
    }
}
