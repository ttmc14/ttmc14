using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Armor.Modules.Features.EyeProtection.Components;

/// <summary>
/// Stores the action and protection provided by a flip-down helmet visor.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
[Access(typeof(MCModuleEyeProtectionSystem))]
public sealed partial class MCModuleEyeProtectionComponent : Component
{
    [DataField]
    public TimeSpan ProtectionTime = TimeSpan.FromSeconds(10);

    [DataField, AutoNetworkedField]
    public EntProtoId ActionId = "MCActionModuleToggleWelding";

    [DataField, AutoNetworkedField]
    public EntityUid? ActionUid;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public bool Enabled;
}
