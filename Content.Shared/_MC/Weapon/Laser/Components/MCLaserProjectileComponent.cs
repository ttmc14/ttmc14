using Content.Shared._MC.Weapon.Laser.Systems;
using Content.Shared.Physics;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Weapon.Laser.Components;

/// <summary>
/// Configures the instantaneous ray and visual effect of a laser projectile.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCLaserProjectileSystem))]
public sealed partial class MCLaserProjectileComponent : Component
{
    [DataField]
    public int CollisionMask = (int) CollisionGroup.Opaque;

    [DataField]
    public float MaxLength = 100f;

    [DataField]
    public EntProtoId EffectId = "MCEffectLaser";
}
