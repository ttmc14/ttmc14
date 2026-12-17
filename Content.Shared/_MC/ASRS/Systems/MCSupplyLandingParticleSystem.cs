using Content.Shared._MC.Explosion;
using Content.Shared._MC.Particles;
using Content.Shared._MC.Particles.Prototypes;
using Content.Shared._RMC14.Map;
using Content.Shared.Maps;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.ASRS.Systems;

internal sealed class MCSupplyLandingParticleSystem : EntitySystem
{
    private static readonly ProtoId<MCParticleEffectPrototype> Dust = "MCParticleSupplyLandingDust";
    private static readonly ProtoId<MCParticleEffectPrototype> Snow = "MCParticleSupplyLandingSnow";

    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedParticleSystem _particles = null!;
    [Dependency] private readonly RMCMapSystem _map = null!;

    /// <summary>
    /// Plays a brief ground effect at the landing site of a delivered supply crate.
    /// </summary>
    public void PlayLanding(EntityCoordinates coordinates)
    {
        if (_net.IsClient || !_map.TryGetTileDef(coordinates, out var tile) || tile.ID == ContentTileDefinition.SpaceID)
            return;

        if (tile.ExplosionSurface == MCExplosionSurface.Water)
            return;

        var effect = tile.ExplosionSurface == MCExplosionSurface.Snow ? Snow : Dust;
        _particles.Play(effect, coordinates);
    }
}
