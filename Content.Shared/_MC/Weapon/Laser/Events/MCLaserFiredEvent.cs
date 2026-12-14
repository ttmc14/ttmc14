using System.Numerics;
using Robust.Shared.Map;

namespace Content.Shared._MC.Weapon.Laser.Events;

/// <summary>
/// Reports the resolved path of a laser on the projectile entity.
/// </summary>
[ByRefEvent]
public readonly record struct MCLaserFiredEvent(MapCoordinates Origin, MapCoordinates End, Vector2 Direction, bool Hit);
