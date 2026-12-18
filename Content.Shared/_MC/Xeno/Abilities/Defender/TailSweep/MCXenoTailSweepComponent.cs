using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Defender.TailSweep;

/// <summary>
/// Configures the Defender's circular tail attack.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoTailSweepSystem))]
public sealed partial class MCXenoTailSweepComponent : Component
{
    [DataField(required: true)]
    public DamageSpecifier Damage = new();

    [DataField]
    public float Range = 1.5f;

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/_MC/Effects/alien_tail_attack.ogg");
}
