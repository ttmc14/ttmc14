using System.Numerics;
using Robust.Shared.Map;

namespace Content.Server._MC.AI.Sensors.Xeno;

/// <summary>
/// Caches local contacts for the agent's combat and survival sensors.
/// </summary>
[RegisterComponent]
[Access(typeof(MCAIXenoPerceptionSystem))]
public sealed partial class MCAIXenoPerceptionComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    internal readonly List<MCAIXenoContact> Contacts = [];

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Grid;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan ObserveAfter;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityCoordinates? DangerPosition;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan DangerUntil;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan DangerSeenAt;

    [ViewVariables(VVAccess.ReadWrite)]
    public Vector2 DangerVelocity;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? DangerSource;
}

internal readonly record struct MCAIXenoContact(EntityUid Target, EntityCoordinates Coordinates, bool Stationary);
