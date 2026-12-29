using System.Linq;
using System.Numerics;
using Content.Shared._RMC14.Attachable.Components;
using Content.Shared._RMC14.Attachable.Systems;
using Content.Shared._RMC14.Damage;
using Content.Shared._RMC14.Movement;
using Content.Shared._RMC14.Weapons.Ranged.Prediction;
using Content.Shared.CombatMode;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Wieldable;
using Content.Shared.Wieldable.Components;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests._MC.Weapons.Range;

[TestFixture]
public sealed class MCMasterkeyTest
{
    [Test]
    public async Task AttachedMasterkeyShotReplicatesBuckshot()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
        });
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var server = pair.Server;
        var client = pair.Client;
        var entities = server.EntMan;
        var session = server.PlayerMan.GetSessionById(client.Session!.UserId);
        var previous = session.AttachedEntity;
        EntityUid shotgun = default;
        NetEntity netShotgun = default;
        NetCoordinates target = default;

        await server.WaitAssertion(() =>
        {
            var origin = new EntityCoordinates(map.Grid, 0.5f, 0.5f);
            var shooter = entities.SpawnAtPosition("MCMobHuman", origin);
            var rifle = entities.SpawnAtPosition("MCWeaponRifleAR12", origin);
            shotgun = entities.SpawnAtPosition("MCAttachmentUnderbarrelShotgun", origin);
            var shell = entities.SpawnAtPosition("MCCartridgeShotgunBuckshot1", origin);
            var holder = (rifle, entities.GetComponent<AttachableHolderComponent>(rifle));
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(shooter, rifle), Is.True);
            Assert.That(server.System<AttachableHolderSystem>().Attach(holder, shotgun, shooter), Is.True);
            Assert.That(server.System<SharedWieldableSystem>().TryWield(rifle,
                entities.GetComponent<WieldableComponent>(rifle), shooter), Is.True);
            server.System<AttachableHolderSystem>().SetSupercedingAttachable(holder, shotgun);
            var ammo = entities.GetComponent<BallisticAmmoProviderComponent>(shotgun);
            Assert.That(server.System<SharedGunSystem>().TryAmmoInsert(shotgun, ammo, shell, shooter, shotgun, 0),
                Is.True);
            server.PlayerMan.SetAttachedEntity(session, shooter);
            server.System<SharedCombatModeSystem>().SetInCombatMode(shooter, true);
            netShotgun = entities.GetNetEntity(shotgun);
            target = entities.GetNetCoordinates(origin.Offset(new Vector2(6f, 0f)));
        });

        await pair.RunTicksSync(10);
        await client.WaitAssertion(() =>
        {
            var shots = client.System<SharedGunPredictionSystem>().ShootRequested(netShotgun, target, null, null,
                client.Session!);
            Assert.That(shots, Has.Count.EqualTo(6));
            ((ClientEntityManager) client.EntMan).RaisePredictiveEvent(new RequestShootEvent
            {
                Coordinates = target,
                Gun = netShotgun,
                Shot = shots!.Select(shot => shot.Id).ToList(),
                LastRealTick = client.System<SharedRMCLagCompensationSystem>().GetLastRealTick(null),
            });
        });
        await pair.RunTicksSync(10);
        await client.WaitAssertion(() =>
        {
            var pellets = client.EntMan.EntityQueryEnumerator<PredictedProjectileServerComponent,
                DamageMultipliersComponent>();
            var count = 0;
            while (pellets.MoveNext(out _, out var multipliers))
            {
                Assert.That(multipliers.Multipliers[DamageMultiplierFlag.Turf], Is.EqualTo(5f));
                Assert.That(multipliers.Multipliers[DamageMultiplierFlag.Breaching], Is.EqualTo(10.8f));
                count++;
            }

            Assert.That(count, Is.EqualTo(6));
        });
        await server.WaitAssertion(() =>
        {
            var ammo = new GetAmmoCountEvent();
            entities.EventBus.RaiseLocalEvent(shotgun, ref ammo);
            Assert.That(ammo.Count, Is.Zero);
            server.PlayerMan.SetAttachedEntity(session, previous);
        });
        await pair.CleanReturnAsync();
    }
}
