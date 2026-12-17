using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Explosion;

/// <summary>
/// Selects an epicenter effect for an inclusive range of blast radii in tiles.
/// </summary>
[DataDefinition]
public readonly partial record struct MCExplosionParticleRule
{
    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Effect { get; init; }

    [DataField]
    public int MinRadius { get; init; }

    [DataField]
    public int? MaxRadius { get; init; }

    /// <summary>
    /// Tints this effect with the underlying tile color and skips it when no tile is available.
    /// </summary>
    [DataField]
    public bool UseTileTint { get; init; }

    /// <summary>
    /// Returns whether the blast radius is within the configured bounds.
    /// </summary>
    public bool MatchesRadius(int radius) =>
        radius >= MinRadius && (MaxRadius is null || radius <= MaxRadius);
}
