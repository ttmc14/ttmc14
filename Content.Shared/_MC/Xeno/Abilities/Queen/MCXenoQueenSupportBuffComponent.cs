using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Queen;

/// <summary>
/// Tracks timed and channeled blessings applied by a Queen.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoQueenSupportSystem))]
public sealed partial class MCXenoQueenSupportBuffComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan FrenzyUntil;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan PlasmaUntil;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextPlasmaPulse;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? BulwarkSource;
}
