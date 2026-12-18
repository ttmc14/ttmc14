using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.General.PrimordialShot;

/// <summary>
/// Allows the strain to use its Primordial projectile actions.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoPrimordialShotSystem))]
public sealed partial class MCXenoPrimordialShooterComponent : Component;
