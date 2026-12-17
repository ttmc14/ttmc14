using System.Numerics;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Explosion;

/// <summary>
/// Sends the particle presentation of an explosion to nearby clients.
/// </summary>
[Serializable, NetSerializable]
public sealed class MCExplosionParticlesEvent(MCExplosionParticleData data) : EntityEventArgs
{
    public readonly MCExplosionParticleData Data = data;
}

/// <summary>
/// Describes the center, material, and selected leading points of a blast for client particles.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct MCExplosionParticleData(
    MapCoordinates Position,
    ProtoId<MCExplosionParticleProfilePrototype> Profile,
    int Radius,
    int? Surface,
    MCExplosionSurface SurfaceKind,
    List<MCExplosionWavePoint> Wave);

/// <summary>
/// A map position reached by the explosion, with a delay relative to the central flash.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct MCExplosionWavePoint(Vector2 Position, float Delay);
