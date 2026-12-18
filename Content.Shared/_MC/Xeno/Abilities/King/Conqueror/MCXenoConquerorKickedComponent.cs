using Content.Shared.Damage;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.King.Conqueror;

/// <summary>
/// Carries the impact from a Conqueror kick until the victim lands.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoConquerorKickSystem))]
public sealed partial class MCXenoConquerorKickedComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid Source;

    [ViewVariables(VVAccess.ReadWrite)]
    public DamageSpecifier Damage = new();

    [ViewVariables(VVAccess.ReadWrite)]
    public bool Impacted;
}
