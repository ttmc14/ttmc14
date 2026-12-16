using Robust.Shared.GameStates;

namespace Content.Shared._MC.Armor.Modules.Features.Vali.Components;

/// <summary>
/// Identifies the Vali module attached to a held weapon and tracks ownership of its drop restriction.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCModuleValiSystem))]
public sealed partial class MCValiWeaponLinkComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid Module;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool AddedDropRestriction;
}
