using Robust.Shared.GameStates;

namespace Content.Shared._MC.Armor.Modules.Features.Vali.Components;

/// <summary>
/// Tracks the green-blood reserve displayed next to a wearer with an equipped Vali module.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCValiIndicatorSystem))]
public sealed partial class MCValiWearerComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public float Fill;

    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<EntityUid, float> ModuleFills = [];
}
