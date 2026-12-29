using Robust.Shared.GameStates;

namespace Content.Shared._RMC14.Damage;

/// <summary>
/// Stores damage multipliers applied by a projectile to targets with matching flags.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(SharedRMCDamageableSystem))]
public sealed partial class DamageMultipliersComponent : Component
{
    [DataField(required: true), AutoNetworkedField]
    public Dictionary<DamageMultiplierFlag, float> Multipliers = new();
}
