using Content.Server._MC.AI.Sensors.Xeno;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server._MC.Xeno.Hive.Planning;

/// <summary>
/// Stores a hive-controlled NPC's current assignment and the castes it can continue to control after evolution.
/// </summary>
[RegisterComponent]
[Access(typeof(MCHivePlanningSystem), typeof(MCAISensorHiveEvolutionSystem))]
public sealed partial class MCHiveMemberComponent : Component
{
    [DataField]
    public Dictionary<EntProtoId, EntProtoId> Evolutions = [];

    [DataField]
    public bool CanRaid = true;

    [ViewVariables(VVAccess.ReadWrite)]
    public MCHiveOrder Order;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntProtoId? SuggestedCaste;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan CheckEvolutionAfter;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityCoordinates Destination;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityCoordinates? WorkPosition;

    [DataField]
    public TimeSpan RouteRetryDelay = TimeSpan.FromSeconds(8);

    [DataField]
    public TimeSpan MaxRouteRetryDelay = TimeSpan.FromSeconds(64);

    [ViewVariables(VVAccess.ReadWrite)]
    internal readonly Dictionary<EntityCoordinates, MCHiveRouteFailure> FailedDestinations = [];
}

internal readonly record struct MCHiveRouteFailure(int Attempts, TimeSpan RetryAt, TimeSpan ForgetAt);

public enum MCHiveOrder : byte
{
    None,
    Plant,
    BuildWell,
    BuildWall,
    BuildDoor,
    StockJelly,
}
