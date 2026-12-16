using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Armor.Modules.Features.Injector.Components;

/// <summary>
/// Configures a wearable reservoir that can transfer and inject reagents.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCModuleInjectorSystem))]
public sealed partial class MCModuleInjectorComponent : Component
{
    [DataField]
    public string Solution = "medication";

    [DataField]
    public EntProtoId TransferAction = "MCActionModuleInjectorTransfer";

    [DataField]
    public EntProtoId InjectAction = "MCActionModuleInjectorInject";

    [DataField(required: true)]
    public TimeSpan TransferTime;

    [DataField(required: true)]
    public FixedPoint2 TransferAmount;

    [DataField(required: true)]
    public FixedPoint2 InjectionLimit;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? TransferActionUid;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? InjectActionUid;

    [ViewVariables(VVAccess.ReadWrite)]
    public DoAfterId? PendingTransfer;
}
