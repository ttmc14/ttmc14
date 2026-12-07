using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Player;

namespace Content.Shared._MC.Weapon.Laser.Events;

/// <summary>
/// Collects beam intersections, including special surfaces and server-side lag compensation.
/// </summary>
[ByRefEvent]
public struct MCLaserTraceEvent(MapId map, CollisionRay ray, float length, ICommonSession? session,
    List<RayCastResults> hits)
{
    public readonly MapId Map = map;
    public readonly CollisionRay Ray = ray;
    public readonly float Length = length;
    public readonly ICommonSession? Session = session;

    public bool NeedsSorting { get; private set; }

    /// <summary>
    /// Removes an entity's current intersections before testing its historical position.
    /// </summary>
    public void RemoveHits(EntityUid uid) => hits.RemoveAll(hit => hit.HitEntity == uid);

    /// <summary>
    /// Adds a custom intersection and records whether the results are still ordered by distance.
    /// </summary>
    public void AddHit(RayCastResults hit)
    {
        if (hits.Count > 0 && hits[^1].Distance > hit.Distance)
            NeedsSorting = true;

        hits.Add(hit);
    }
}
