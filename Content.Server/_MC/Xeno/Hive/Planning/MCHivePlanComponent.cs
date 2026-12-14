using Content.Shared._MC.Xeno.Hive.Planning;
using Content.Shared.Roles;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server._MC.Xeno.Hive.Planning;

/// <summary>
/// Records the intended layout and the next actionable steps on each grid occupied by this hive.
/// </summary>
[RegisterComponent]
[Access(typeof(MCHivePlanningSystem))]
public sealed partial class MCHivePlanComponent : Component
{
    [DataField]
    public ProtoId<MCHivePlanPrototype> Strategy = "MCHivePlanDefault";

    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<EntityUid, Vector2i> Centers = [];

    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<EntityCoordinates, MCHiveOrder> Sites = [];

    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<EntityCoordinates, MCHiveOrder> Pending = [];

    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<EntityCoordinates, EntityUid> Obstructions = [];

    [ViewVariables(VVAccess.ReadWrite)]
    internal readonly Dictionary<EntityCoordinates, (EntityUid Builder, TimeSpan Expires)> Reservations = [];

    [ViewVariables(VVAccess.ReadWrite)]
    internal readonly Dictionary<(EntityUid Grid, Vector2i Index, bool? Planting, ProtoId<JobPrototype> Role),
        (MCHivePlanningSystem.BaseTile Tile, TimeSpan Expires)> SurveyCache = [];

    [ViewVariables(VVAccess.ReadWrite)]
    internal TimeSpan PruneSurveyCacheAt;
}
