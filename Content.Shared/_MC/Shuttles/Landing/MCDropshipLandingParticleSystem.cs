using Content.Shared._MC.Particles;
using Content.Shared._MC.Shuttles.Landing.Events;
using Robust.Shared.Network;

namespace Content.Shared._MC.Shuttles.Landing;

/// <summary>
/// Controls configured landing emitters during a dropship's approach.
/// </summary>
public sealed class MCDropshipLandingParticleSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedParticleSystem _particles = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCDropshipLandingParticlesComponent, DropshipDestinationApproachEvent>(OnApproach);
    }

    private void OnApproach(
        Entity<MCDropshipLandingParticlesComponent> destination,
        ref DropshipDestinationApproachEvent args)
    {
        if (_net.IsClient)
            return;

        if (args.Approaching)
        {
            _particles.SetEmitter(destination, destination.Comp.Effect);
            return;
        }

        _particles.SetEmitter(destination, null);
    }
}
