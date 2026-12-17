using Robust.Shared.Serialization;

namespace Content.Shared._MC.Explosion;

/// <summary>
/// Selects the particles produced when an explosion strikes a tile.
/// </summary>
[Serializable, NetSerializable]
public enum MCExplosionSurface : byte
{
    Dust,
    Snow,
    Water,
}
