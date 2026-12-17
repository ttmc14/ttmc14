using Robust.Shared.GameStates;

namespace Content.Shared._MC.Armor.Modules.Features.Pluto;

/// <summary>
/// Conceals the wearer's condition from xenomorphs when the module is installed in equipped armor.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCModulePlutoSystem))]
public sealed partial class MCModulePlutoComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Wearer;
}
