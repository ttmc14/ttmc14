using Content.Shared._RMC14.Xenonids.Acid;
using Content.Shared.Actions;

namespace Content.Shared._MC.Xeno.Abilities.General.Corrosion;

public sealed partial class MCXenoCorrodeActionEvent : EntityTargetActionEvent
{
    [DataField]
    public XenoAcidStrength Strength = XenoAcidStrength.Normal;

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(50);

    [DataField]
    public int DamagePerSecond = 8;
}
