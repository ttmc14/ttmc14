using System.Numerics;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Roomba;

/// <summary>
/// Describes a successful pickup in grid coordinates before the item enters the console.
/// </summary>
[Serializable, NetSerializable]
public sealed class MCRoombaPickupEvent(NetEntity item, NetCoordinates start, Vector2 end, Angle rotation)
    : EntityEventArgs
{
    public readonly NetEntity Item = item;
    public readonly NetCoordinates Start = start;
    public readonly Vector2 End = end;
    public readonly Angle Rotation = rotation;
}
