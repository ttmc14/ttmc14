using Robust.Shared.Map;

namespace Content.Server._MC.AI;

/// <summary>
/// Tracks targets this agent has recently failed to reach.
/// </summary>
[RegisterComponent]
[Access(typeof(MCAISystem))]
public sealed partial class MCAIUnreachableTargetsComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<EntityUid, TimeSpan> RetryAt = new();

    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<EntityCoordinates, TimeSpan> DestinationRetryAt = [];
}
