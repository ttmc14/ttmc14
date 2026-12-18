using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Weapons.Impact;

/// <summary>
/// Selects the particle effect played by an entity when its projectile or thrown impact is confirmed.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCImpactParticleSystem))]
public sealed partial class MCParticleOnImpactComponent : Component
{
    [DataField]
    public ProtoId<MCParticleEffectPrototype>? Effect;

    /// <summary>
    /// Color applied to layers that accept tint.
    /// </summary>
    [DataField]
    public Color Tint = Color.White;

    [DataField]
    public ProtoId<MCParticleEffectPrototype>? Trail;

    [DataField]
    public bool UseTargetSurface;

    [DataField]
    public bool PlayOnLand;

    [DataField]
    public bool TrailRequiresPrimed;
}
