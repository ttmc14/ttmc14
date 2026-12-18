using Content.Shared._MC.Particles.Components;
using Content.Shared.Destructible;
using Content.Shared.IgnitionSource;
using Content.Shared.Light;
using Robust.Shared.Map;
using Robust.Shared.Network;

namespace Content.Shared._MC.Particles;

/// <summary>
/// Updates cosmetic particles in response to ignition and breakage.
/// </summary>
public sealed class MCEnvironmentalParticleSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedParticleSystem _particles = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        SubscribeLocalEvent<MCParticleOnIgnitionComponent, IgnitionEvent>(OnIgnition);
        SubscribeLocalEvent<MCParticleOnBreakComponent, BreakageEventArgs>(OnBreak);
        SubscribeLocalEvent<MCParticleOnBreakComponent, FixtureLightBrokenEvent>(OnLightBroken);
    }

    private void OnIgnition(Entity<MCParticleOnIgnitionComponent> entity, ref IgnitionEvent args)
    {
        if (_net.IsClient)
            return;

        if (args.Ignite)
        {
            _particles.SetEmitter(entity, entity.Comp.Effect);
            return;
        }

        _particles.SetEmitter(entity, null);
    }

    private void OnBreak(Entity<MCParticleOnBreakComponent> entity, ref BreakageEventArgs args)
    {
        PlayBreakEffect(entity, Color.White);
    }

    private void OnLightBroken(Entity<MCParticleOnBreakComponent> entity, ref FixtureLightBrokenEvent args)
    {
        PlayBreakEffect(entity, args.Color);
    }

    private void PlayBreakEffect(Entity<MCParticleOnBreakComponent> entity, Color tint)
    {
        if (_net.IsClient)
            return;

        var facing = _transform.GetWorldRotation(entity).GetCardinalDir();
        var offset = entity.Comp.OriginOffsets.GetValueOrDefault(facing, entity.Comp.OriginOffset);
        _particles.Play(entity.Comp.Effect, new EntityCoordinates(entity, offset), tint: tint);
    }
}
