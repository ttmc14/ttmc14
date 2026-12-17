using Content.Shared._MC.Weapon.Vali.Effects;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared._MC.Weapon.Vali.Components;

/// <summary>
/// Stores the reagents and the single prepared dose in a Harvester weapon.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCWeaponValiSystem))]
public sealed partial class MCWeaponValiComponent : Component
{
    #region Actions

    [DataField, AutoNetworkedField]
    public EntProtoId ActionSelectReagentId = "MCActionValiSelectReagent";

    [DataField, AutoNetworkedField]
    public EntityUid? ActionSelectReagent;

    #endregion

    #region Reagent

    [DataField]
    public Dictionary<ProtoId<ReagentPrototype>, MCWeaponValiReagentData> ReagentData = new();

    [DataField, AutoNetworkedField]
    public Dictionary<ProtoId<ReagentPrototype>, FixedPoint2> Reagents = new();

    [DataField, AutoNetworkedField]
    public FixedPoint2 ReagentCapacity = 30;

    [DataField, AutoNetworkedField]
    public ProtoId<ReagentPrototype>? Reagent;

    [DataField, AutoNetworkedField]
    public ProtoId<ReagentPrototype>? SelectedReagent;

    [DataField, AutoNetworkedField]
    public SpriteSpecifier.Rsi ReagentDefaultIcon;

    [DataField, AutoNetworkedField]
    public TimeSpan ReagentSelectDelay = TimeSpan.FromSeconds(2);

    [ViewVariables(VVAccess.ReadWrite)]
    public DoAfterId? ReagentSelectDoAfterId;

    [DataField, AutoNetworkedField]
    public TimeSpan ReagentFillDelay = TimeSpan.FromSeconds(1);

    [ViewVariables(VVAccess.ReadWrite)]
    public DoAfterId? ReagentFillDoAfterId;

    [ViewVariables(VVAccess.ReadWrite)]
    public DoAfterId? HealDoAfterId;
    #endregion

    #region Examine

    [DataField, AutoNetworkedField]
    public int ExamineGroupPriority = 10;

    #endregion

    /// <remarks>
    /// Per prepared dose.
    /// </remarks>
    [DataField, AutoNetworkedField]
    public FixedPoint2 ReagentUsage = 5;

    /// <remarks>
    /// Green blood collected by a linked Vali module on a hit against a living xenonid.
    /// </remarks>
    [DataField, AutoNetworkedField]
    public float HarvestAmount = 20;
}

[DataDefinition, Serializable]
public partial struct MCWeaponValiReagentData
{
    [DataField]
    public SpriteSpecifier.Rsi Icon;

    [DataField]
    public List<MCWeaponReagentEffect> Effects = new();
}
