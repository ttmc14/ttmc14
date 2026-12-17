using Robust.Shared.Serialization;

namespace Content.Shared._MC.Particles.Events;

/// <summary>
/// Requests a transient cosmetic effect at a map position on receiving clients.
/// </summary>
[Serializable, NetSerializable]
public sealed class MCParticleBurstEvent(MCParticleBurst burst) : EntityEventArgs
{
    public readonly MCParticleBurst Burst = burst;
}

