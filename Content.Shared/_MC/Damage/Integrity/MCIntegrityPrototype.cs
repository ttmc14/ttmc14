using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Damage.Integrity;

[Prototype("MCIntegrity")]
public sealed partial class MCIntegrityPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = string.Empty;
}
