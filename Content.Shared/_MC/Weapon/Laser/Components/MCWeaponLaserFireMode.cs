using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._MC.Weapon.Laser.Components;

/// <summary>
/// Defines the projectile, battery cost and gun settings for one selectable laser mode.
/// </summary>
[DataDefinition, Serializable]
public partial struct MCWeaponLaserFireMode()
{
    [DataField]
    public SelectiveFire? Trigger;

    [DataField]
    public EntProtoId ProjectileId;

    /// <summary>
    /// Fixed charge cost per shot. When omitted, a full cell provides <see cref="Shots"/> shots.
    /// </summary>
    [DataField]
    public int? Consumption;

    [DataField]
    public int Shots = 50;

    [DataField]
    public float FireRate = 1f;

    [DataField]
    public SoundSpecifier? FireSound;

    [DataField]
    public SpriteSpecifier.Rsi? Icon;
}
