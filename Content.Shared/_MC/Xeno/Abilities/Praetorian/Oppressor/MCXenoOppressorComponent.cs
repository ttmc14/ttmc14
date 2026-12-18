using Content.Shared.Damage;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Praetorian.Oppressor;

/// <summary>
/// Configures the Oppressor's close-range attack and enables its tail abilities.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoOppressorSystem))]
public sealed partial class MCXenoOppressorComponent : Component
{
    [DataField(required: true)]
    public DamageSpecifier DislocateDamage = new();
}
