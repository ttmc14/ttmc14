using Robust.Shared.GameStates;

namespace Content.Shared._MC.Armor.Modules.Features.Vali.Components;

/// <summary>
/// Displays the necrosis overlay while at least one of the wearer's modules is at a dangerous boost stage.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCValiIndicatorSystem))]
public sealed partial class MCValiNecrosisEffectComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public TimeSpan StartedAt;

    [ViewVariables(VVAccess.ReadWrite)]
    public HashSet<EntityUid> Modules = [];
}
