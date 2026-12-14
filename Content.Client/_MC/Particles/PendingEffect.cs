using Content.Shared._MC.Particles;
using Content.Shared._MC.Particles.Prototypes;

namespace Content.Client._MC.Particles;

public struct PendingEffect(MCParticleBurst burst, MCParticleEffectPrototype effect, float duration)
{
    public readonly MCParticleBurst Burst = burst;
    public readonly MCParticleEffectPrototype Effect = effect;
    public readonly float Duration = duration;
    public float Age;
}
