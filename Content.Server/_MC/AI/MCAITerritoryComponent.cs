using Robust.Shared.Prototypes;

namespace Content.Server._MC.AI;

/// <summary>
/// Restricts normal movement to selected areas of the agent's home grid.
/// </summary>
[RegisterComponent]
[Access(typeof(MCAIFloorNavigationSystem))]
public sealed partial class MCAITerritoryComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Home;

    [DataField]
    public HashSet<EntProtoId> Excluded = [];

    [DataField]
    public bool ExcludeUnmarked;

    [DataField]
    public bool OpenBarricades = true;
}
