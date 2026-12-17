using Robust.Shared.GameStates;

namespace Content.Shared._MC.Armor.Modules.Features.Mimir;

/// <summary>
/// Stores the gas permeability of one part of a Mimir suit.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCMimirSealSystem))]
public sealed partial class MCMimirSealComponent : Component
{
    [DataField(required: true), AutoNetworkedField]
    public float Leakage;
}
