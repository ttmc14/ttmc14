using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Defender.Soak;

/// <summary>
/// Tracks damage taken during Steel Crest's Soak window.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoSoakSystem))]
public sealed partial class MCXenoSoakComponent : Component
{
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(6);

    [DataField]
    public FixedPoint2 DamageThreshold = 140;

    [DataField]
    public FixedPoint2 Healing = 80;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan? ExpiresAt;

    [ViewVariables(VVAccess.ReadWrite)]
    public FixedPoint2 DamageTaken;
}
