using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.General.AcidSpray;

/// <summary>
/// Tracks the remaining grid tiles of a spray after it has been released.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
[Access(typeof(MCXenoAcidSpraySystem))]
public sealed partial class MCXenoAcidSprayWaveComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid Grid;

    [ViewVariables(VVAccess.ReadWrite)]
    public Vector2i Previous;

    [ViewVariables(VVAccess.ReadWrite)]
    public readonly Queue<Vector2i> Remaining = new();

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? DamageSource;

    [ViewVariables(VVAccess.ReadWrite), AutoPausedField]
    public TimeSpan NextStep;
}
