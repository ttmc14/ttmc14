using Content.Shared.Chemistry.Reagent;
using Content.Shared.DoAfter;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Armor.Modules.Features.Vali.Components;

/// <summary>
/// Stores Vali's green blood, boost configuration and connection to a harvester.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCModuleValiSystem))]
public sealed partial class MCModuleValiComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Resource;

    [DataField(required: true)]
    public float ResourceMax;

    [DataField(required: true)]
    public TimeSpan ResourceDrainTime;

    [DataField(required: true)]
    public TimeSpan RechargeTime;

    [DataField(required: true)]
    public TimeSpan ConnectTime;

    [DataField(required: true)]
    public TimeSpan NecrosisWarningThreshold;

    [DataField(required: true)]
    public TimeSpan NecrosisDangerThreshold;

    [DataField(required: true)]
    public TimeSpan NecrosisThreshold;

    [DataField(required: true)]
    public TimeSpan NecrosisRepeatInterval;

    [DataField(required: true)]
    public float NecrosisDamage;

    [DataField(required: true)]
    public float StaminaRecovery;

    [DataField(required: true)]
    public float MinimumSpeedDivisor;

    [DataField(required: true)]
    public float GorgerBaseDrain;

    [DataField(required: true)]
    public float GorgerReserveFraction;

    [DataField(required: true)]
    public float GorgerPlasmaMultiplier;

    [DataField(required: true)]
    public MCValiBoostProfile StandardBoost = new();

    [DataField(required: true)]
    public MCValiBoostProfile OverchargedBoost = new();

    [DataField]
    public Dictionary<ProtoId<ReagentPrototype>, MCValiReagentBonus> ReagentBonuses = new();

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Wearer;

    [ViewVariables(VVAccess.ReadWrite)]
    public DoAfterId? PendingConnection;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan BoostAvailableAt;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public bool Boosted;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public bool Overcharged;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? ConnectedWeaponUid;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public float MovementModifier = 1;

    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<EntProtoId, EntityUid?> ActionUids = new();
}
