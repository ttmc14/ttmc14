using Content.Shared.FixedPoint;

namespace Content.Shared._MC.Armor.Modules.Features.Vali.Components;

[DataDefinition]
public sealed partial class MCValiReagentBonus
{
    [DataField(required: true)] public FixedPoint2 Minimum;
    [DataField] public float Brute;
    [DataField] public float Burn;
    [DataField] public float Toxin;
    [DataField] public float Stamina;
    [DataField] public float Slowdown;
}
