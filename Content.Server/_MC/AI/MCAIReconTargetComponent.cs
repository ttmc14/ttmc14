using Content.Server._MC.Xeno.Hive.Planning;

namespace Content.Server._MC.AI;

/// <summary>
/// Shares the position of a nuclear objective with autonomous xenos on the same grid.
/// </summary>
[RegisterComponent]
[Access(typeof(MCHivePlanningSystem))]
public sealed partial class MCAIReconTargetComponent : Component
{
    [DataField]
    public bool ObserveOnly;
}
