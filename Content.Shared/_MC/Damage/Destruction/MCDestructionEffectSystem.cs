using Content.Shared._MC.Damage.Destruction.Components;
using Content.Shared._MC.Particles;
using Content.Shared.Destructible;
using Robust.Shared.Analyzers;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Damage.Destruction;

/// <summary>
/// Plays configured cosmetic effects when entity destruction is confirmed.
/// </summary>
public sealed partial class MCDestructionEffectSystem : EntitySystem
{
    [Dependency] private INetManager _net = null!;
    [Dependency] private IPrototypeManager _prototypes = null!;
    [Dependency] private MCSharedParticleSystem _particles = null!;
    [Dependency] private SharedAudioSystem _audio = null!;
    [Dependency] private SharedTransformSystem _transform = null!;

    [SubscribeLocalEvent]
    private void OnDestruction(Entity<MCDestructionEffectComponent> entity, ref DestructionEventArgs args)
    {
        if (_net.IsClient || !_prototypes.TryIndex(entity.Comp.Effect, out var effect))
            return;

        var position = _transform.GetMapCoordinates(entity);
        if (position.MapId == MapId.Nullspace)
            return;

        _particles.Play(effect.Particle, position, intensity: effect.ParticleIntensity);

        if (effect.Sound is { } sound)
            _audio.PlayPvs(sound, _transform.GetMoverCoordinates(entity));
    }
}
