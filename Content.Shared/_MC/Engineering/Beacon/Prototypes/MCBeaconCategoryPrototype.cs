using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Engineering.Beacon.Prototypes;

[Prototype("MCBeaconCategory")]
public sealed partial class MCBeaconCategoryPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = string.Empty;
}
