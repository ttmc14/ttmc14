using Robust.Shared.GameStates;

namespace Content.Shared.Damage.Components;

/// <summary>
/// Controls whether a projectile can hit this object without targeting it directly.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(RequireProjectileTargetSystem))]
public sealed partial class RequireProjectileTargetComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Active = true;

    /// <summary>
    /// The base chance that an untargeted projectile hits a hard fixture. One represents 100%.
    /// Directional cover may use a value above one to account for projectile modifiers.
    /// A null value uses the default direct-target rule.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float? UntargetedHitChance;
}
