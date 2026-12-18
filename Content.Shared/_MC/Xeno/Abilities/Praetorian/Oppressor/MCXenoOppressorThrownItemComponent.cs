using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Praetorian.Oppressor;

/// <summary>
/// Stores one Oppressor throw's size-dependent impact damage.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoOppressorThrowSystem))]
public sealed partial class MCXenoOppressorThrownItemComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid Source;

    [ViewVariables(VVAccess.ReadWrite)]
    public int Damage;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool Hit;
}
