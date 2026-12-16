using Robust.Shared.GameStates;

namespace Content.Shared._MC.Armor.Modules.Features.Vali.Components;

/// <summary>
/// Tracks the schedule and reagent effects of an active Vali boost.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCModuleValiSystem))]
public sealed partial class MCValiActiveBoostComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan StartedAt;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextDrain;

    [ViewVariables(VVAccess.ReadWrite)]
    public MCValiNecrosisStage NecrosisStage;

    [ViewVariables(VVAccess.ReadWrite)]
    public float BruteMultiplier = 1;

    [ViewVariables(VVAccess.ReadWrite)]
    public float BurnMultiplier = 1;

    [ViewVariables(VVAccess.ReadWrite)]
    public float ToxinHealing;

    [ViewVariables(VVAccess.ReadWrite)]
    public float StaminaMultiplier = 1;
}

public enum MCValiNecrosisStage : byte
{
    None,
    Warning,
    Danger,
    Final,
}
