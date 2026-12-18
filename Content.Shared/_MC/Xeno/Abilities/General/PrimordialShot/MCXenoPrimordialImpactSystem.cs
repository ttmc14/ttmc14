using Content.Shared._MC.Knockback;
using Content.Shared._MC.Smoke.Systems;
using Content.Shared._MC.StatusEffects.SlowdownStacks;
using Content.Shared._MC.StatusEffects.Stun;
using Content.Shared._MC.Vehicle.Operated.Components;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared.Damage;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.Projectiles;
using Content.Shared.Stunnable;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Abilities.General.PrimordialShot;

public sealed class MCXenoPrimordialImpactSystem : EntitySystem
{
    private static readonly EntProtoId RocketAcid = "MCXenoGlobadierRocketAcid";

    [Dependency] private readonly DamageableSystem _damage = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCKnockbackSystem _knockback = null!;
    [Dependency] private readonly MCSmokeSystem _smoke = null!;
    [Dependency] private readonly MCSlowdownStacksSystem _slowdown = null!;
    [Dependency] private readonly MCStunSystem _stun = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly SharedMapSystem _map = null!;
    [Dependency] private readonly SharedStunSystem _sharedStun = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoPrimordialImpactComponent, ProjectileHitEvent>(OnHit);
        SubscribeLocalEvent<MCXenoPrimordialImpactComponent, EntityTerminatingEvent>(OnTerminate);
    }

    private void OnHit(Entity<MCXenoPrimordialImpactComponent> projectile, ref ProjectileHitEvent args)
    {
        if (_net.IsClient || projectile.Comp.Spent || _hive.FromSameHive(projectile.Owner, args.Target))
            return;

        if (projectile.Comp.Steam && HasComp<HumanoidAppearanceComponent>(args.Target))
        {
            _sharedStun.TryKnockdown(args.Target, TimeSpan.FromSeconds(2), true);
            _stun.Stagger(args.Target, TimeSpan.FromSeconds(2));
            _slowdown.AdjustSlowdown(args.Target, 3f);
            _knockback.KnockbackFrom(args.Target, projectile, 7f, 10f);
        }

        if (!projectile.Comp.Rocket)
            return;

        if (HasComp<MCVehicleOperatedComponent>(args.Target))
            args.Damage = new DamageSpecifier { DamageDict = { ["MCBurn"] = 117 } };

        DetonateRocket(projectile, args.Target);
    }

    private void OnTerminate(Entity<MCXenoPrimordialImpactComponent> projectile, ref EntityTerminatingEvent args)
    {
        var transform = Transform(projectile);
        if (_net.IsClient || transform.GridUid is not { } grid || TerminatingOrDeleted(grid))
            return;

        if (projectile.Comp.Smoke is { } smoke)
            _smoke.Setup(transform.Coordinates, 3, smoke, projectile.Owner);

        if (projectile.Comp.Rocket && !projectile.Comp.Spent)
            DetonateRocket(projectile, projectile.Owner);
    }

    private void DetonateRocket(Entity<MCXenoPrimordialImpactComponent> projectile, EntityUid target)
    {
        projectile.Comp.Spent = true;
        var coordinates = Transform(target).Coordinates;
        var damage = new DamageSpecifier { DamageDict = { ["MCBurn"] = 90 } };
        foreach (var victim in _lookup.GetEntitiesInRange<HumanoidAppearanceComponent>(coordinates, 2f))
        {
            if (_hive.FromSameHive(projectile.Owner, victim.Owner) ||
                !_interaction.InRangeUnobstructed(victim.Owner, coordinates, 2f))
            {
                continue;
            }

            _damage.TryChangeDamage(victim.Owner, damage, origin: projectile, armorPiercing: 10);
            _stun.Stagger(victim.Owner, TimeSpan.FromSeconds(4));
            if (!_mobs.IsDead(victim.Owner))
                _knockback.KnockbackFrom(victim.Owner, projectile, 6f, 8f);
        }

        ScatterRocketAcid(projectile, coordinates);
    }

    private void ScatterRocketAcid(EntityUid projectile, EntityCoordinates center)
    {
        if (Transform(projectile).GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var map))
            return;

        var hit = _map.TileIndicesFor(grid, map, center);
        for (var x = -1; x <= 1; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                var indices = hit + new Vector2i(x, y);
                if (!_map.TryGetTileRef(grid, map, indices, out var tile) || tile.Tile.IsEmpty)
                    continue;

                var coordinates = _map.ToCenterCoordinates(tile);
                if ((x != 0 || y != 0) && !_interaction.InRangeUnobstructed(projectile, coordinates, 2f))
                    continue;

                var acid = Spawn(RocketAcid, coordinates);
                _hive.SetSameHive(projectile, acid);
            }
        }
    }
}
