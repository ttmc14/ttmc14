using Content.Shared._MC.Damage;
using Content.Shared._MC.Damage.Blood;
using Content.Shared.Damage;

namespace Content.IntegrationTests._MC.Damage.Blood;

public sealed class MCBloodParticleTest
{
    /// <summary>
    /// Checks that only MC brute damage counts towards the spray threshold and starts the cooldown.
    /// </summary>
    [Test]
    public async Task BloodSprayRequiresFiveMCBruteDamage()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });

        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var mob = server.EntMan.SpawnAtPosition("MCMobHuman", map.GridCoords);
            var blood = server.EntMan.GetComponent<MCParticleBloodComponent>(mob);
            var damageable = server.EntMan.GetComponent<DamageableComponent>(mob);
            var previous = blood.NextSpray;
            var mixed = new DamageSpecifier
            {
                DamageDict =
                {
                    [MCDamageableSystem.DamageBruteId] = 4,
                    [MCDamageableSystem.DamageBurnId] = 10,
                    ["Blunt"] = 10,
                    ["Slash"] = 10,
                    ["Piercing"] = 10,
                },
            };
            server.EntMan.EventBus.RaiseLocalEvent(mob, new DamageChangedEvent(damageable, mixed, false, null, null));
            Assert.That(blood.NextSpray, Is.EqualTo(previous));

            var brute = new DamageSpecifier(server.ProtoMan.Index(MCDamageableSystem.DamageBruteId), 5);
            server.EntMan.EventBus.RaiseLocalEvent(mob, new DamageChangedEvent(damageable, brute, false, null, null));
            Assert.That(blood.NextSpray, Is.GreaterThan(previous));
        });

        await server.WaitPost(() => server.EntMan.DeleteEntity(map.MapUid));
        await pair.CleanReturnAsync();
    }
}
