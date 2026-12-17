using Content.Shared._MC.Power.Battery;
using Content.Shared._MC.Power.Battery.Components;
using Content.Shared._MC.Power.Battery.Events;
using Content.Shared._MC.Weapon.Laser.Components;
using Content.Shared._MC.Weapon.Laser.Events;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Utility;

namespace Content.Shared._MC.Weapon.Laser.Systems;

public sealed partial class MCWeaponLaserSystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly SharedContainerSystem _container = null!;
    [Dependency] private readonly MCBatterySystem _mcBattery = null!;

    private void InitializeAmmunition()
    {
        SubscribeLocalEvent<MCWeaponLaserAmmoComponent, MCBatteryChargeChangedEvent>(OnCellChargeChanged,
            after: [typeof(MCBatteryVisualsSystem)]);
        SubscribeLocalEvent<MCWeaponLaserComponent, TakeAmmoEvent>(OnTakeAmmo);
        SubscribeLocalEvent<MCWeaponLaserComponent, GetAmmoCountEvent>(OnGetAmmoCount);
    }

    private void OnTakeAmmo(Entity<MCWeaponLaserComponent> entity, ref TakeAmmoEvent args)
    {
        if (entity.Comp.Mode is not { } mode || !TryGetInstalledBattery(entity.AsNullable(), out var cell))
            return;

        var cost = GetShotCost(mode, cell.Comp);
        if (cost <= 0f)
            return;

        var count = Math.Min(args.Shots, (int) (cell.Comp.Charge / cost));
        if (count <= 0)
        {
            args.Reason = Loc.GetString("mc-weapon-laser-failed-low-ammo");
            return;
        }

        for (var i = 0; i < count; i++)
        {
            var projectile = Spawn(mode.ProjectileId, args.Coordinates);
            args.Ammo.Add((projectile, _gun.EnsureShootable(projectile)));
        }

        _mcBattery.SetCharge(cell.AsNullable(), cell.Comp.Charge - count * cost);
        UpdateShots(entity);
    }

    private static float GetShotCost(MCWeaponLaserFireMode mode, MCBatteryComponent battery) =>
        mode.Consumption ?? (mode.Shots > 0 ? battery.MaxCharge / mode.Shots : 0f);

    private void OnGetAmmoCount(Entity<MCWeaponLaserComponent> entity, ref GetAmmoCountEvent args)
    {
        UpdateShots(entity);

        args.Count = entity.Comp.Shots;
        args.Capacity = entity.Comp.Capacity;
    }

    private void OnCellChargeChanged(Entity<MCWeaponLaserAmmoComponent> cell, ref MCBatteryChargeChangedEvent args)
    {
        if (_net.IsClient)
            return;

        if (float.Abs(args.Charge - args.PreviousCharge) < 1e-5f)
            return;

        var gun = Transform(cell).ParentUid;
        if (!TryComp<MCWeaponLaserComponent>(gun, out var laser))
            return;

        if (args.Charge < args.MaxCharge)
        {
            var ev = new MCLaserCellChargeChangedEvent(gun, cell.Owner);
            RaiseLocalEvent(Transform(gun).ParentUid, ref ev);
        }

        UpdateShots((gun, laser));
    }

    private bool TryGetAmmo(Entity<MCWeaponLaserComponent> entity, out Entity<MCWeaponLaserAmmoComponent> ammoEntity)
    {
        ammoEntity = default;

        if (!_container.TryGetContainer(entity, entity.Comp.ContainerId, out var container))
            return false;

        if (!container.ContainedEntities.TryFirstOrNull(out var uid) ||
            !TryComp<MCWeaponLaserAmmoComponent>(uid, out var component))
            return false;

        ammoEntity = (uid.Value, component);
        return true;
    }

    /// <summary>
    /// Resolves the battery currently installed in the gun's laser cell slot.
    /// </summary>
    public bool TryGetInstalledBattery(Entity<MCWeaponLaserComponent?> gun, out Entity<MCBatteryComponent> cell)
    {
        cell = default;
        if (!Resolve(gun, ref gun.Comp, false) || !TryGetAmmo((gun.Owner, gun.Comp), out var ammo) ||
            !TryComp<MCBatteryComponent>(ammo.Owner, out var battery))
            return false;

        cell = (ammo.Owner, battery);
        return true;
    }

    private void UpdateShots(Entity<MCWeaponLaserComponent> entity)
    {
        var shots = 0;
        var capacity = 0;
        if (entity.Comp.Mode is { } mode && TryGetInstalledBattery(entity.AsNullable(), out var cell))
        {
            var cost = GetShotCost(mode, cell.Comp);
            if (cost > 0f)
            {
                shots = (int) (cell.Comp.Charge / cost);
                capacity = mode.Consumption is null ? mode.Shots : (int) (cell.Comp.MaxCharge / cost);
            }
        }

        if (entity.Comp.Shots == shots && entity.Comp.Capacity == capacity)
            return;

        entity.Comp.Shots = shots;
        entity.Comp.Capacity = capacity;
        DirtyFields(entity, entity.Comp, null,
            nameof(MCWeaponLaserComponent.Shots), nameof(MCWeaponLaserComponent.Capacity));
    }
}
