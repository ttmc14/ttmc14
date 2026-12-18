using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Shared._MC.Power.Battery;
using Content.Shared._MC.Vehicle.Operated;
using Content.Shared._MC.Weapon.Laser.Components;
using Content.Shared._MC.Weapon.Laser.Systems;
using Content.Shared._MC.Weapons.AttackModeSelection.Core.Events;
using Content.Shared._MC.Xeno.Abilities.Evasion;
using Content.Shared._MC.Xeno.Abilities.Panther.EvasiveManeuvers;
using Content.Shared._MC.Xeno.Abilities.Warlock.Shield;
using Content.Shared._MC.Xeno.Abilities.Warlock.Shield.Components;
using Content.Shared._RMC14.Movement;
using Content.Shared._RMC14.Projectiles;
using Content.Shared._RMC14.Weapons.Ranged.Prediction;
using Content.Shared.Actions.Components;
using Content.Shared.CombatMode;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Wieldable;
using Content.Shared.Wieldable.Components;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests;

[TestFixture]
public sealed class MCLaserTest
{
    private const string Prototypes = """
        - type: entity
          parent: MCWeaponEnergyCarbine
          id: MCTestLaserCarbine
          components:
          - type: RMCSelectiveFire
            scatterWielded: 0
            scatterUnwielded: 0

        - type: entity
          id: MCTestLaserTarget
          components:
          - type: Physics
            bodyType: Dynamic
          - type: Fixtures
            fixtures:
              target:
                shape: !type:PhysShapeAabb
                  bounds: "-0.15,-0.15,0.15,0.15"
                layer:
                - Opaque
          - type: Damageable
          - type: LagCompensation

        - type: entity
          parent: MCTestLaserTarget
          id: MCTestLaserEvadingTarget
          components:
          - type: Evasion
            evasion: 350

        - type: entity
          parent: MCLaserCarabineAuto
          id: MCTestLaserAccuracyShot
          components:
          - type: RMCProjectileAccuracy
            accuracy: 500
            minAccuracy: -1

        - type: entity
          parent: MCLaserCarabineAuto
          id: MCTestShieldBreakingLaser
          components:
          - type: Projectile
            damage:
              types:
                MCBurn: 350
        """;

    [Test]
    public async Task SpreadCostsOneShotAndHitsThreeIndependentTargets()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });
        await pair.LoadPrototypes([Prototypes]);
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var server = pair.Server;
        var entities = server.EntMan;
        await server.WaitAssertion(() =>
        {
            var origin = new EntityCoordinates(map.MapUid, 0f, 3f);
            var gun = entities.SpawnEntity("MCTestLaserCarbine", origin);
            var select = new MCAttackModeSelectionEvent("Spread");
            entities.EventBus.RaiseLocalEvent(gun, ref select);
            var component = entities.GetComponent<GunComponent>(gun);
            Assert.That(component.SelectedMode, Is.EqualTo(SelectiveFire.SemiAuto));

            var slot = server.System<SharedContainerSystem>().GetContainer(gun, "gun_magazine");
            var cell = slot.ContainedEntities.Single();
            var battery = server.System<MCBatterySystem>();
            var cost = battery.GetMaxCharge(cell) / 12;
            battery.SetCharge(cell, cost);

            var targets = new List<EntityUid>();
            foreach (var offset in new[] { -0.61f, 0f, 0.61f })
            {
                targets.Add(entities.SpawnEntity("MCTestLaserTarget", origin.Offset(new Vector2(7f, offset))));
            }

            var cover = entities.SpawnEntity("MCTestLaserTarget", origin.Offset(new Vector2(2f, 0f)));
            entities.EnsureComponent<RequireProjectileTargetComponent>(cover);
            var ammo = new TakeAmmoEvent(4, [], origin, null);
            entities.EventBus.RaiseLocalEvent(gun, ammo);
            Assert.That(ammo.Ammo, Has.Count.EqualTo(1));
            var pellet = ammo.Ammo.Single().Entity!.Value;
            var accuracy = entities.GetComponent<RMCProjectileAccuracyComponent>(pellet).Accuracy;
            Assert.That(accuracy.Float(), Is.EqualTo(100f));
            Assert.That(battery.GetCharge(cell), Is.Zero);
            server.System<SharedGunSystem>().Shoot(gun, component, ammo.Ammo, origin,
                origin.Offset(Vector2.UnitX), out _);

            foreach (var uid in targets)
            {
                Assert.That(entities.GetComponent<DamageableComponent>(uid).TotalDamage.Float(), Is.EqualTo(35f));
            }

            Assert.That(entities.GetComponent<DamageableComponent>(cover).TotalDamage.Float(), Is.Zero);
            var empty = new TakeAmmoEvent(1, [], origin, null);
            entities.EventBus.RaiseLocalEvent(gun, empty);
            Assert.That(empty.Ammo, Is.Empty);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task WeaponAccuracyDeterminesWhetherTheBeamContinuesPastAnEvadingTarget()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });
        await pair.LoadPrototypes([Prototypes]);
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var server = pair.Server;
        var entities = server.EntMan;
        await server.WaitAssertion(() =>
        {
            var origin = new EntityCoordinates(map.MapUid, 0f, 3f);
            var shooter = entities.SpawnEntity("MCMobHuman", origin);
            var gun = entities.SpawnEntity("MCTestLaserCarbine", origin);
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(shooter, gun), Is.True);
            var front = entities.SpawnEntity("MCTestLaserEvadingTarget", origin.Offset(new Vector2(3f, 0f)));
            var aim = origin.Offset(new Vector2(6f, 0f));
            var back = entities.SpawnEntity("MCTestLaserTarget", aim);
            var frontDamage = entities.GetComponent<DamageableComponent>(front);
            var backDamage = entities.GetComponent<DamageableComponent>(back);

            // The real TE-C grip multipliers put the two chances on opposite sides of every possible roll.
            Fire();
            Assert.That(frontDamage.TotalDamage.Float(), Is.Zero);
            Assert.That(backDamage.TotalDamage.Float(), Is.EqualTo(20f));

            var wieldable = entities.GetComponent<WieldableComponent>(gun);
            Assert.That(server.System<SharedWieldableSystem>().TryWield(gun, wieldable, shooter), Is.True);
            Fire();
            Assert.That(frontDamage.TotalDamage.Float(), Is.EqualTo(20f));
            Assert.That(backDamage.TotalDamage.Float(), Is.EqualTo(20f));

            void Fire()
            {
                var shot = entities.SpawnEntity("MCTestLaserAccuracyShot", origin);
                server.System<SharedGunSystem>().Shoot(gun, entities.GetComponent<GunComponent>(gun),
                    shot, origin, aim, out _, shooter);
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task LaserPassesThroughTheShootersMotorbike()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });
        await pair.LoadPrototypes([Prototypes]);
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var server = pair.Server;
        var entities = server.EntMan;
        await server.WaitAssertion(() =>
        {
            var origin = new EntityCoordinates(map.MapUid, 0f, 3f);
            var shooter = entities.SpawnEntity("MCMobHuman", origin);
            var bike = entities.SpawnEntity("MCVehicleRiddenMotorbike", origin.Offset(new Vector2(2f, 0f)));
            var target = entities.SpawnEntity("MCTestLaserTarget", origin.Offset(new Vector2(5f, 0f)));
            var bikeDamage = entities.GetComponent<DamageableComponent>(bike);
            var targetDamage = entities.GetComponent<DamageableComponent>(target);
            var vehicles = server.System<MCVehicleOperatedSystem>();
            Assert.That(vehicles.TrySetOperator(bike, shooter), Is.True);

            Fire();
            Assert.That(bikeDamage.TotalDamage.Float(), Is.Zero);
            Assert.That(targetDamage.TotalDamage.Float(), Is.EqualTo(20f));

            Assert.That(vehicles.TryRemoveOperated(bike), Is.True);
            Fire();
            Assert.That(bikeDamage.TotalDamage.Float(), Is.GreaterThan(0f));
            Assert.That(targetDamage.TotalDamage.Float(), Is.EqualTo(20f));

            void Fire()
            {
                var beam = entities.SpawnEntity("MCTestLaserAccuracyShot", origin);
                var projectile = entities.GetComponent<ProjectileComponent>(beam);
                server.System<SharedProjectileSystem>().SetShooter(beam, projectile, shooter);
                var laser = entities.GetComponent<MCLaserProjectileComponent>(beam);
                var position = server.System<SharedTransformSystem>().ToMapCoordinates(origin);
                server.System<MCLaserProjectileSystem>().Fire((beam, laser), position, Vector2.UnitX, bike, null, null);
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ActiveRunnerAndPantherDodgeTheSameBeam()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });
        await pair.LoadPrototypes([Prototypes]);
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var server = pair.Server;
        var entities = server.EntMan;
        await server.WaitAssertion(() =>
        {
            var origin = new EntityCoordinates(map.MapUid, 0f, 3f);
            var aim = origin.Offset(new Vector2(7f, 0f));
            var gun = entities.SpawnEntity("MCTestLaserCarbine", origin);
            var runner = entities.SpawnEntity("MCXenoRunner", origin.Offset(new Vector2(2f, 0f)));
            var panther = entities.SpawnEntity("MCXenoPanther", origin.Offset(new Vector2(4f, 0f)));
            var back = entities.SpawnEntity("MCTestLaserTarget", aim);
            var runnerDamage = entities.GetComponent<DamageableComponent>(runner);
            var pantherDamage = entities.GetComponent<DamageableComponent>(panther);
            var backDamage = entities.GetComponent<DamageableComponent>(back);
            var evader = entities.EnsureComponent<MCXenoEvaderComponent>(runner);
            var maneuvers = new MCXenoEvasiveManeuversActionEvent();
            entities.EventBus.RaiseLocalEvent(panther, maneuvers);

            Fire();
            Assert.That(evader.Stacks, Is.EqualTo(20f));
            Assert.That(runnerDamage.TotalDamage.Float(), Is.Zero);
            Assert.That(pantherDamage.TotalDamage.Float(), Is.Zero);
            Assert.That(backDamage.TotalDamage.Float(), Is.EqualTo(20f));

            entities.EventBus.RaiseLocalEvent(panther, maneuvers);
            Fire();
            Assert.That(evader.Stacks, Is.EqualTo(40f));
            Assert.That(pantherDamage.TotalDamage.Float(), Is.Positive);
            var hitPanther = pantherDamage.TotalDamage;

            entities.RemoveComponent<MCXenoEvaderComponent>(runner);
            Fire();
            Assert.That(runnerDamage.TotalDamage.Float(), Is.Positive);
            Assert.That(pantherDamage.TotalDamage, Is.EqualTo(hitPanther));
            Assert.That(backDamage.TotalDamage.Float(), Is.EqualTo(20f));

            void Fire()
            {
                var shot = entities.SpawnEntity("MCTestLaserAccuracyShot", origin);
                server.System<SharedGunSystem>().Shoot(gun, entities.GetComponent<GunComponent>(gun),
                    shot, origin, aim, out _);
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task WarlockReflectsHeldLasersAndReleasesThemForwardWhenTheShieldBreaks()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });
        await pair.LoadPrototypes([Prototypes]);
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var server = pair.Server;
        var entities = server.EntMan;
        var transform = server.System<SharedTransformSystem>();
        EntityUid warlock = default, gun = default, shield = default, beam = default;
        MCXenoShieldActionEvent toggle = default!;
        var incoming = new Vector2(0.4f, 1f);
        await server.WaitAssertion(() =>
        {
            warlock = entities.SpawnEntity("MCXenoWarlock", map.GridCoords);
            var action = entities.SpawnEntity("MCActionXenoPsychicShield", map.GridCoords);
            toggle = new MCXenoShieldActionEvent
            {
                Performer = warlock,
                Action = (action, entities.GetComponent<ActionComponent>(action)),
            };
            shield = OpenShield();
            var start = OnShield(new Vector2(-1f, -3f));
            gun = entities.SpawnEntity("MCTestLaserCarbine", start);
            var front = OnShield(new Vector2(1.25f, -3f));
            var rearShotTarget = entities.SpawnEntity("MCTestLaserTarget", front);
            Fire(OnShield(new Vector2(1.25f, 1f)), front);
            Assert.That(Damage(rearShotTarget), Is.EqualTo(20f));
            entities.DeleteEntity(rearShotTarget);

            beam = Fire(start, OnShield(new Vector2(-1f, -3f) + incoming));
            Assert.That(entities.GetComponent<TransformComponent>(beam).ParentUid, Is.EqualTo(shield));
            Assert.That(entities.GetComponent<MCXenoShieldInstanceComponent>(shield).Integrity, Is.EqualTo(330f));
        });

        // Hold the beam past the laser carrier's normal despawn timer.
        await pair.RunSeconds(0.15f);
        await server.WaitAssertion(() =>
        {
            var held = transform.ToCoordinates(shield, transform.GetMapCoordinates(beam));
            var bounced = OnShield(held.Position + new Vector2(incoming.X, -incoming.Y) * 3f);
            var reflectedTarget = entities.SpawnEntity("MCTestLaserTarget", bounced);
            entities.EventBus.RaiseLocalEvent(warlock, toggle);
            Assert.That(Damage(reflectedTarget), Is.EqualTo(20f));
            entities.DeleteEntity(reflectedTarget);

            shield = OpenShield();
            var start = OnShield(new Vector2(1.25f, -4f));
            var behind = OnShield(new Vector2(1.25f, 3f));
            var victim = entities.SpawnEntity("MCTestLaserTarget", behind);
            Fire(start, behind);
            Assert.That(Damage(victim), Is.Zero);
            Fire(start, behind, "MCTestShieldBreakingLaser");
            Assert.That(entities.HasComponent<MCXenoShieldActiveComponent>(warlock), Is.False);
            Assert.That(Damage(victim), Is.EqualTo(370f));
        });

        await pair.CleanReturnAsync();

        EntityUid OpenShield()
        {
            entities.EventBus.RaiseLocalEvent(warlock, toggle);
            return entities.GetComponent<MCXenoShieldActiveComponent>(warlock).ShieldUid!.Value;
        }

        EntityCoordinates OnShield(Vector2 offset)
            => transform.ToCoordinates(map.MapUid, transform.ToMapCoordinates(new EntityCoordinates(shield, offset)));

        EntityUid Fire(EntityCoordinates from, EntityCoordinates to, string prototype = "MCLaserCarabineAuto")
        {
            var shot = entities.SpawnEntity(prototype, from);
            server.System<SharedGunSystem>().Shoot(gun, entities.GetComponent<GunComponent>(gun), shot, from, to, out _);
            return shot;
        }

        float Damage(EntityUid uid) => entities.GetComponent<DamageableComponent>(uid).TotalDamage.Float();
    }

    [Test]
    public async Task MovingTargetIsHitAtObservedTickUntilBlockedByCover()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });
        await pair.LoadPrototypes([Prototypes]);
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        var server = pair.Server;
        var entities = server.EntMan;
        var origin = new EntityCoordinates(map.MapUid, 0f, 3f);
        var aim = origin.Offset(new Vector2(5f, 0f));
        var timing = server.ResolveDependency<IGameTiming>();
        EntityUid shooter = default, gun = default, target = default;
        GameTick observed = default;
        await server.WaitPost(() =>
        {
            shooter = entities.SpawnEntity("MCMobHuman", origin);
            gun = entities.SpawnEntity("MCTestLaserCarbine", origin);
            Assert.That(server.System<SharedHandsSystem>().TryPickupAnyHand(shooter, gun), Is.True);
            target = entities.SpawnEntity("MCTestLaserTarget", aim);
            observed = timing.CurTick;
        });

        await pair.RunSeconds(0.15f);
        await server.WaitAssertion(() =>
        {
            var session = server.PlayerMan.Sessions.Single();
            server.System<SharedTransformSystem>().SetCoordinates(target, aim.Offset(Vector2.UnitY));
            server.System<SharedRMCLagCompensationSystem>().SetLastRealTick(session.UserId, observed);
            var damage = entities.GetComponent<DamageableComponent>(target);
            var previous = session.AttachedEntity;
            server.PlayerMan.SetAttachedEntity(session, shooter);
            server.System<SharedCombatModeSystem>().SetInCombatMode(shooter, true);
            server.System<SharedGunPredictionSystem>().ShootRequested(entities.GetNetEntity(gun),
                entities.GetNetCoordinates(aim), null, null, session);
            server.PlayerMan.SetAttachedEntity(session, previous);
            Assert.That(damage.TotalDamage.Float(), Is.EqualTo(20f));

            server.System<SharedRMCLagCompensationSystem>().SetLastRealTick(session.UserId, timing.CurTick);
            Fire();
            Assert.That(damage.TotalDamage.Float(), Is.EqualTo(20f));

            server.System<SharedRMCLagCompensationSystem>().SetLastRealTick(session.UserId, observed);
            var wall = entities.SpawnEntity("MCTestLaserTarget", origin.Offset(new Vector2(2f, 0)));
            Fire();
            Assert.That(damage.TotalDamage.Float(), Is.EqualTo(20f));
            Assert.That(entities.GetComponent<DamageableComponent>(wall).TotalDamage.Float(), Is.EqualTo(20f));

            void Fire()
            {
                var ammo = new TakeAmmoEvent(1, [], origin, null);
                entities.EventBus.RaiseLocalEvent(gun, ammo);
                server.System<SharedGunSystem>().Shoot(gun, entities.GetComponent<GunComponent>(gun),
                    ammo.Ammo, origin, aim, out _, shooter, userSession: session);
            }
        });

        await pair.Client.WaitAssertion(() =>
        {
            var client = pair.Client;
            var clientEntities = client.EntMan;
            var start = new EntityCoordinates(map.CMapUid, 0f, 12f);
            var ignored = clientEntities.SpawnEntity("MCTestLaserTarget", start.Offset(new Vector2(2f, 0f)));
            clientEntities.EnsureComponent<RequireProjectileTargetComponent>(ignored);
            var beam = clientEntities.SpawnEntity("MCLaserCarabineSpread", start);
            var transform = client.System<SharedTransformSystem>();
            var laser = clientEntities.GetComponent<MCLaserProjectileComponent>(beam);
            client.System<MCLaserProjectileSystem>().Fire((beam, laser), transform.ToMapCoordinates(start),
                Vector2.UnitX, null, null, client.Session);

            var segments = clientEntities.EntityQueryEnumerator<MetaDataComponent, TransformComponent>();
            var farthest = 0f;
            while (segments.MoveNext(out var meta, out var xform))
            {
                if (meta.EntityPrototype?.ID != "MCEffectLaser" || xform.MapID != map.MapId)
                    continue;

                var position = transform.GetWorldPosition(xform);
                if (MathF.Abs(position.Y - start.Position.Y) < 0.001f)
                    farthest = MathF.Max(farthest, position.X);
            }

            // The final one-tile sprite is centered half a tile before the end of the ray.
            Assert.That(farthest, Is.EqualTo(7.5f).Within(0.001f));
        });

        await pair.CleanReturnAsync();
    }
}
