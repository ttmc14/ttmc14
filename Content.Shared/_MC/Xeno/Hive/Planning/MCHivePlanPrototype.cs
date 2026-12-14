using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Hive.Planning;

/// <summary>
/// Configures autonomous hive construction and the roles favored by hive evolution planning.
/// </summary>
[Prototype("mcHivePlan")]
public sealed partial class MCHivePlanPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = string.Empty;

    [DataField]
    public EntProtoId WellAction { get; private set; } = "MCActionXenoPlaceAcidWell";

    [DataField]
    public EntProtoId Wall { get; private set; } = "MCWallXenoResinThick";

    [DataField]
    public EntProtoId Door { get; private set; } = "MCDoorXenoResinThick";

    [DataField]
    public EntProtoId PrimaryBuilder { get; private set; } = "MCXenoDrone";

    [DataField]
    public EntProtoId AdvancedBuilder { get; private set; } = "MCXenoHivelord";

    [DataField]
    public EntProtoId PreferredGuard { get; private set; } = "MCXenoDefender";

    [DataField]
    public int WellRadius { get; private set; } = 3;

    [DataField]
    public float ConstructionObstructionRange { get; private set; } = 14f;

    [DataField]
    public int TileSurveyLimit { get; private set; } = 512;

    [DataField]
    public int ReuseSurveyRadius { get; private set; } = 8;
}
