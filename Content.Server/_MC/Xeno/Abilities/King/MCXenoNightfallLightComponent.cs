namespace Content.Server._MC.Xeno.Abilities.King;

/// <summary>
/// Stores the requested light setting during a Nightfall blackout.
/// </summary>
[RegisterComponent]
[Access(typeof(MCXenoKingNightfallSystem))]
public sealed partial class MCXenoNightfallLightComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan ExpiresAt;
}
