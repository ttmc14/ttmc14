using Content.Server._MC.AI.Sensors.Xeno;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server._MC.AI.Hive;

/// <summary>
/// Stores a hive-controlled NPC's current assignment and the castes it can continue to control after evolution.
/// </summary>
[RegisterComponent]
[Access(typeof(MCAIHiveSystem), typeof(MCAISensorHiveEvolutionSystem))]
public sealed partial class MCAIHiveMemberComponent : Component
{
    [DataField]
    public Dictionary<EntProtoId, EntProtoId> Evolutions = [];

    [ViewVariables(VVAccess.ReadWrite)]
    public MCAIHiveOrder Order;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntProtoId? SuggestedCaste;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan CheckEvolutionAfter;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityCoordinates Destination;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityCoordinates? WorkPosition;

    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<EntityCoordinates, TimeSpan> FailedDestinations = [];
}

public enum MCAIHiveOrder : byte
{
    None,
    Plant,
    BuildWell,
    BuildWall,
    BuildDoor,
    StockJelly,
}
