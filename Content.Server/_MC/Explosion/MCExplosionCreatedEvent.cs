using Content.Server.Explosion.EntitySystems;
using Content.Shared._MC.Explosion;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server._MC.Explosion;

[ByRefEvent]
internal readonly record struct MCExplosionCreatedEvent(
    MapCoordinates Epicenter,
    ProtoId<MCExplosionParticleProfilePrototype> Profile,
    int Radius,
    IEnumerable<ExplosionGridTileFlood> Grids,
    MCExplosionDirectionalVisual? Directional);
