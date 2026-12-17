using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Blessings.Prototypes;

[Prototype("MCXenoBlessingsGroup")]
public sealed partial class MCXenoBlessingsGroupPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = string.Empty;

    [DataField]
    public LocId Title;
}
