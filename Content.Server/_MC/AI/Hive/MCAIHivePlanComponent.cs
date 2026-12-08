using Robust.Shared.Map;

namespace Content.Server._MC.AI.Hive;

/// <summary>
/// Records the intended layout and the next actionable steps on each grid occupied by this hive.
/// </summary>
[RegisterComponent]
[Access(typeof(MCAIHiveSystem))]
public sealed partial class MCAIHivePlanComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<EntityUid, Vector2i> Centers = [];

    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<EntityCoordinates, MCAIHiveOrder> Sites = [];

    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<EntityCoordinates, MCAIHiveOrder> Pending = [];

    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<EntityCoordinates, EntityUid> Obstructions = [];
}
