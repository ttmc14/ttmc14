using Content.Shared._MC.Weapon.Laser.Components;
using Content.Shared._MC.Weapons.AttackModeSelection.Core.Events;
using Content.Shared._RMC14.Weapons.Ranged;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;

namespace Content.Shared._MC.Weapon.Laser.Systems;

/// <summary>
/// Applies the selected laser firing mode to the gun and its cell ammunition supply.
/// </summary>
public sealed partial class MCWeaponLaserSystem : EntitySystem
{
    private static readonly VerbCategory Modes =
        new("mc-verb-categories-weapon-laser-modes", "/Textures/Interface/AdminActions/tricks.png", iconsOnly: false) { Columns = 1 };

    [Dependency] private readonly RMCSelectiveFireSystem _selectiveFire = null!;
    [Dependency] private readonly SharedGunSystem _gun = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        InitializeAmmunition();
        InitializeAppearance();

        SubscribeLocalEvent<MCWeaponLaserComponent, ComponentStartup>(OnStartup);

        SubscribeLocalEvent<MCWeaponLaserComponent, GetVerbsEvent<Verb>>(OnGetVerbs);
        SubscribeLocalEvent<MCWeaponLaserComponent, MCAttackModeSelectionEvent>(OnModeSelect);

        SubscribeLocalEvent<MCWeaponLaserComponent, GetFireModesEvent>(OnGetFireModes);
    }

    private void OnStartup(Entity<MCWeaponLaserComponent> entity, ref ComponentStartup args)
    {
        SetMode(entity, entity.Comp.StartingMode);
        UpdateAppearance(entity);
    }

    private void OnGetVerbs(Entity<MCWeaponLaserComponent> entity, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        foreach (var (key, mode) in entity.Comp.Modes)
        {
            args.Verbs.Add(new Verb
            {
                Text = key,
                Icon = mode.Icon,
                Category = Modes,
                Act = () => SetMode(entity, key),
            });
        }
    }

    private void OnModeSelect(Entity<MCWeaponLaserComponent> entity, ref MCAttackModeSelectionEvent args) =>
        SetMode(entity, args.Id);

    private static void OnGetFireModes(Entity<MCWeaponLaserComponent> entity, ref GetFireModesEvent args)
    {
        if (entity.Comp.Mode?.Trigger is not { } trigger)
            return;

        args.Modes = trigger;
        args.Set = trigger;
    }

    private void SetMode(Entity<MCWeaponLaserComponent> entity, string modeKey)
    {
        if (!entity.Comp.Modes.TryGetValue(modeKey, out var mode))
        {
            Log.Error($"Mode {modeKey} not found");
            return;
        }

        entity.Comp.Mode = mode;
        DirtyField(entity, entity.Comp, nameof(MCWeaponLaserComponent.Mode));

        UpdateShots(entity);

        if (!TryComp<GunComponent>(entity, out var gunComponent))
        {
            Log.Error("Not a gun!");
            return;
        }

        if (TryComp<RMCSelectiveFireComponent>(entity, out var selective))
        {
            _selectiveFire.SetBaseFireRate((entity, selective), mode.FireRate);
            return;
        }

        gunComponent.FireRate = mode.FireRate;
        Dirty(entity, gunComponent);

        _gun.RefreshModifiers(entity.Owner);
    }
}
