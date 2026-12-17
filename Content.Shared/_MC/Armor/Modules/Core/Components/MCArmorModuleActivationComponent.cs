using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Armor.Modules.Core.Components;

/// <summary>
/// Gives the wearer an action for an installed armor module.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCArmorModuleActivationSystem))]
public sealed partial class MCArmorModuleActivationComponent : Component
{
    [DataField(required: true)]
    public EntProtoId ActionId;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? ActionUid;
}
