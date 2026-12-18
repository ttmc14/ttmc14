using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Particles.Components;

/// <summary>
/// Plays a cosmetic effect at the entity's current position while the emitter is enabled.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCSharedParticleSystem))]
public sealed partial class MCParticleEmitterComponent : Component
{
    [DataField, AutoNetworkedField]
    public ProtoId<MCParticleEffectPrototype> Effect;

    [DataField, AutoNetworkedField]
    public bool Enabled = true;

    /// <summary>
    /// Modulates layers that accept tint.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Color Tint = Color.White;

    /// <summary>
    /// Samples the emitter's local point light for particles that accept tint.
    /// </summary>
    [DataField]
    public bool UseLightColor;

    [ViewVariables(VVAccess.ReadWrite)]
    public ProtoId<MCParticleEffectPrototype>? PlayingEffect;

    [ViewVariables(VVAccess.ReadWrite)]
    public MapCoordinates PreviousPosition;

    [ViewVariables(VVAccess.ReadWrite)]
    public float Age;
}
