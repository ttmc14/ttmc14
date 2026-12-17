using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Hive.Prototypes;

[Prototype("MCXenoHivePsypointType")]
public sealed partial class MCXenoHivePsypointTypePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = string.Empty;

    [DataField]
    public LocId Name;
}
