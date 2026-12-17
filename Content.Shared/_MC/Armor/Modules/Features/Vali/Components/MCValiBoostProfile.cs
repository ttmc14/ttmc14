namespace Content.Shared._MC.Armor.Modules.Features.Vali.Components;

/// <summary>
/// Per-cycle green blood cost and healing for one Vali boost setting.
/// </summary>
[DataDefinition]
public sealed partial class MCValiBoostProfile
{
    [DataField(required: true)]
    public int BloodCost;

    [DataField(required: true)]
    public float BruteHealing;

    [DataField(required: true)]
    public float BurnHealing;

    [DataField(required: true)]
    public float ToxinMultiplier;
}
