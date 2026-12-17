using Content.Shared.Damage;

namespace Content.Shared._MC.Damage;

public static class MCDamageSpecifier
{
    /// <summary>
    /// Returns the MC brute damage in the specifier.
    /// </summary>
    public static float GetBrute(this DamageSpecifier damageSpecifier) =>
        damageSpecifier.DamageDict.GetValueOrDefault(MCDamageableSystem.DamageBruteId.Id).Float();

    /// <summary>
    /// Returns the combined brute and burn damage supported by the MCStructural container.
    /// </summary>
    public static float GetMCStructuralDamage(this DamageSpecifier damageSpecifier)
    {
        var damage = damageSpecifier.DamageDict;
        var brute = damage.GetValueOrDefault(MCDamageableSystem.DamageBruteId.Id);
        var burn = damage.GetValueOrDefault(MCDamageableSystem.DamageBurnId.Id);
        return (brute + burn).Float();
    }
}
