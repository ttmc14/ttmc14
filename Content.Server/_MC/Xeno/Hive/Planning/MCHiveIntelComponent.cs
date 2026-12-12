using Robust.Shared.Map;

namespace Content.Server._MC.Xeno.Hive.Planning;

/// <summary>
/// Stores one hive's observations and reservations for shared objectives.
/// </summary>
[RegisterComponent]
[Access(typeof(MCHivePlanningSystem))]
public sealed partial class MCHiveIntelComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    internal readonly Dictionary<EntityUid, MCHiveMinerReservation> Miners = [];

    [ViewVariables(VVAccess.ReadWrite)]
    internal readonly Dictionary<EntityUid, EntityUid> MinerByRaider = [];

    [ViewVariables(VVAccess.ReadWrite)]
    internal readonly Dictionary<EntityUid, MCHiveResponseAssignment> Responses = [];

    [ViewVariables(VVAccess.ReadWrite)]
    internal readonly Dictionary<(EntityUid Grid, Vector2i Sector), MCHiveIntelSector> Sectors = [];

    [ViewVariables(VVAccess.ReadWrite)]
    internal TimeSpan PruneAt;

    [ViewVariables(VVAccess.ReadWrite)]
    internal readonly Dictionary<EntityUid, MCHiveReconSighting> ObservedObjectives = [];
}

internal readonly record struct MCHiveMinerReservation(EntityUid Agent, TimeSpan Expires);

internal readonly record struct MCHiveReconSighting(
    EntityCoordinates Position, EntityUid? Carrier, EntityUid Reporter, TimeSpan ObservedAt);

internal readonly record struct MCHiveResponseAssignment(EntityCoordinates Site, TimeSpan Expires);

internal sealed class MCHiveIntelSector
{
    public TimeSpan VisitedAt;
    public EntityCoordinates Contact;
    public EntityUid Reporter;
    public int EnemyCount;
    public TimeSpan ObservedAt;
    public TimeSpan HazardUntil;

}
