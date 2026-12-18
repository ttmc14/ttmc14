using Content.Shared.Damage;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.General.Corrosion;

/// <summary>
/// Tracks an object's timed corrosion after a xenomorph coats it in acid.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoCorrosionSystem))]
public sealed partial class MCXenoCorrodingComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan ExpiresAt;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextTick;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Source;

    [ViewVariables(VVAccess.ReadWrite)]
    public DamageSpecifier Damage = new();
}
