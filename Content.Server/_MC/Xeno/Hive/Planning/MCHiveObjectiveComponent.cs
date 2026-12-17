namespace Content.Server._MC.Xeno.Hive.Planning;

/// <summary>
/// Stores the shared demolition target index for one map.
/// </summary>
[RegisterComponent]
[Access(typeof(MCHivePlanningSystem))]
public sealed partial class MCHiveObjectiveComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    internal readonly List<EntityUid> Miners = [];

    [ViewVariables(VVAccess.ReadWrite)]
    internal readonly List<EntityUid> Reactors = [];

    [ViewVariables(VVAccess.ReadWrite)]
    internal readonly List<EntityUid> ReconTargets = [];
}
