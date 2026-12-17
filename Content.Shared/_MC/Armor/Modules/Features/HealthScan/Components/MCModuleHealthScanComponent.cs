using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Armor.Modules.Features.HealthScan.Components;

/// <summary>
/// Grants access to the equipped armor module's health scanner.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCModuleHealthScanSystem))]
public sealed partial class MCModuleHealthScanComponent : Component
{
    [DataField]
    public EntProtoId ActionId = "MCActionModuleMedicalScan";

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? ActionUid;
}
