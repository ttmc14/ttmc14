using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Spitter.Globadier;

/// <summary>
/// Identifies a healing glob and configures the healing it releases at impact.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoGlobadierHealSystem))]
public sealed partial class MCXenoGlobadierHealComponent : Component
{
    [DataField]
    public float Range = 2f;

    [DataField]
    public float Healing = 30f;
}
