using Content.Shared._MC.Damage;
using Content.Shared._MC.Particles.Components;
using Content.Shared.Damage;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests._MC.Vehicle.Damage;

public sealed class MCVehicleParticleTest
{
    /// <summary>
    /// Checks that smoke intensity follows only MC structural damage, including after repairs.
    /// </summary>
    [Test]
    public async Task MotorbikeSmokeChangesWithDamageAndStopsAfterRepair()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });
        var (server, client) = pair;
        var map = await pair.CreateTestMap();
        var damageSystem = server.System<DamageableSystem>();
        var vehicle = EntityUid.Invalid;

        await server.WaitPost(() =>
        {
            vehicle = server.EntMan.SpawnAtPosition("MCVehicleRiddenMotorbike", map.GridCoords);
        });

        var stages = new (int Brute, int Burn, int Blunt, string Effect)[]
        {
            (90, 0, 60, "MCParticleVehicleSmoke"),
            (90, 60, 0, "MCParticleVehicleSmokeHeavy"),
            (0, 0, 90, null),
            (0, 0, 0, null),
        };

        foreach (var (brute, burn, blunt, expected) in stages)
        {
            await server.WaitPost(() =>
            {
                var damageable = server.EntMan.GetComponent<DamageableComponent>(vehicle);
                var damage = new DamageSpecifier
                {
                    DamageDict =
                    {
                        [MCDamageableSystem.DamageBruteId] = brute,
                        [MCDamageableSystem.DamageBurnId] = burn,
                        ["Blunt"] = blunt,
                    },
                };
                damageSystem.SetDamage(vehicle, damageable, damage);
            });

            await pair.RunTicksSync(5);
            await client.WaitAssertion(() =>
            {
                var emitter = client.EntMan.GetComponent<MCParticleEmitterComponent>(pair.ToClientUid(vehicle));
                Assert.That(emitter.Enabled ? emitter.Effect.Id : null, Is.EqualTo(expected));
            });
        }

        await server.WaitPost(() => server.EntMan.DeleteEntity(map.MapUid));
        await pair.CleanReturnAsync();
    }
}
