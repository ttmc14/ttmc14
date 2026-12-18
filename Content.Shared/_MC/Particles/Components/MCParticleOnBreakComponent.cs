using System.Numerics;
using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Particles.Components;

/// <summary>
/// Configures a cosmetic burst when an entity or its light breaks.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCEnvironmentalParticleSystem))]
public sealed partial class MCParticleOnBreakComponent : Component
{
    [DataField(required: true)]
    public ProtoId<MCParticleEffectPrototype> Effect;

    /// <summary>
    /// Burst origin in entity-local coordinates.
    /// </summary>
    [DataField]
    public Vector2 OriginOffset;

    /// <summary>
    /// Overrides the burst origin for sprites whose visible centers vary by facing.
    /// </summary>
    [DataField]
    public Dictionary<Direction, Vector2> OriginOffsets = new();
}
