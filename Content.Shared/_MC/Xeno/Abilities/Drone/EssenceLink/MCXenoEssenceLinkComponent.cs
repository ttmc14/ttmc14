using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Drone.EssenceLink;

/// <summary>
/// Maintains one healing link and its attunement level for a drone.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
[Access(typeof(MCXenoEssenceLinkSystem))]
public sealed partial class MCXenoEssenceLinkComponent : Component
{
    public const int MaxLevel = 3;

    [DataField, AutoNetworkedField]
    public EntityUid? Target;

    [DataField, AutoNetworkedField]
    public int Level;

    [DataField]
    public int Range = 6;

    [DataField]
    public int StartRange = 1;

    [DataField]
    public TimeSpan Windup = TimeSpan.FromSeconds(3);

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan PulseInterval = TimeSpan.FromSeconds(2);

    [DataField]
    public TimeSpan LevelInterval = TimeSpan.FromSeconds(10);

    [DataField]
    public float Regeneration = 0.012f;

    [DataField]
    public float SharedHealing = 0.1f;

    [DataField]
    public float PlasmaPerHealth = 2f;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextPulse;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextLevel;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextWarning;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public bool InRange;
}
