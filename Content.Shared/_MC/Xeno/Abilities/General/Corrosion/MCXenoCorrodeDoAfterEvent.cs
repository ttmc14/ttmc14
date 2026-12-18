using Content.Shared._RMC14.Xenonids.Acid;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Xeno.Abilities.General.Corrosion;

[Serializable, NetSerializable]
public sealed partial class MCXenoCorrodeDoAfterEvent : SimpleDoAfterEvent
{
    public readonly NetEntity Action;

    public readonly XenoAcidStrength Strength;

    public readonly TimeSpan Duration;

    public readonly int DamagePerSecond;

    public MCXenoCorrodeDoAfterEvent(
        NetEntity action,
        XenoAcidStrength strength,
        TimeSpan duration,
        int damagePerSecond)
    {
        Action = action;
        Strength = strength;
        Duration = duration;
        DamagePerSecond = damagePerSecond;
    }
}
