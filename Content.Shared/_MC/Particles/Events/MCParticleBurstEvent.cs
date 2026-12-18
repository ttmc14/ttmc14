using Robust.Shared.Serialization;

namespace Content.Shared._MC.Particles.Events;

/// <summary>
/// Requests a transient effect at a map position or at a visible entity on receiving clients.
/// </summary>
[Serializable, NetSerializable]
public sealed class MCParticleBurstEvent(MCParticleBurst burst, NetEntity? origin = null) : EntityEventArgs
{
    public readonly MCParticleBurst Burst = burst;
    public readonly NetEntity? Origin = origin;
}

