using Robust.Shared.GameStates;

namespace Content.Shared._MC.Weapons.Range.Cover;

/// <summary>
/// Gives a sniper projectile a lower chance of hitting directional cover on its way past it.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCProjectileCoverSystem))]
public sealed partial class MCSniperProjectileComponent : Component;
