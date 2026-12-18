using Content.Shared.Damage;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Defender.SteelHeadbutt;

/// <summary>
/// Gives Steel Crest a targeted attack whose impact depends on its defensive stance.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoSteelHeadbuttSystem))]
public sealed partial class MCXenoSteelHeadbuttComponent : Component
{
    [DataField(required: true)]
    public DamageSpecifier Damage = new();

    [DataField(required: true)]
    public DamageSpecifier CrestDamage = new();
}
