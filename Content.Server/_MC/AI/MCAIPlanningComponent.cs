using Content.Server._MC.AI.Planner;

namespace Content.Server._MC.AI;

/// <summary>
/// Stores the immutable GOAP rules assembled from the agent's presets.
/// </summary>
[RegisterComponent]
[Access(typeof(MCAISystem))]
public sealed partial class MCAIPlanningComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    internal MCAIPlanningDomain Domain = null!;

    [ViewVariables(VVAccess.ReadWrite)]
    internal MCAIState? LastObservedState;

    [ViewVariables(VVAccess.ReadWrite)]
    internal int PreviousMemoryRevision = -1;

    [ViewVariables(VVAccess.ReadWrite)]
    internal TimeSpan? LastUpdated;
}
