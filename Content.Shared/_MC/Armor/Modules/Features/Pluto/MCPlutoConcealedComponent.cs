using Robust.Shared.GameStates;

namespace Content.Shared._MC.Armor.Modules.Features.Pluto;

/// <summary>
/// Marks a wearer whose health is hidden from xenomorphs. The server tracks the modules providing concealment.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCModulePlutoSystem))]
public sealed partial class MCPlutoConcealedComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public HashSet<EntityUid> Modules = new();
}
