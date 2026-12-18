using Content.Shared._MC.Xeno.Hive.Components;

namespace Content.Shared._MC.Xeno.Hive.Join;

/// <summary>
/// Notifies the larva queue that a silo or a calling ruler can now host spawns.
/// </summary>
[ByRefEvent]
public readonly record struct MCBurrowedLarvaSpawnPointAvailableEvent(Entity<MCXenoHiveComponent> Hive);
