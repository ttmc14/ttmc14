using Content.Shared._MC.Particles.Prototypes;
using Robust.Shared.Map;

namespace Content.Client._MC.Particles;

/// <summary>
/// Tracks the world areas rendered by all viewports since the last simulation frame.
/// </summary>
internal sealed class MCParticleViews
{
    private readonly List<(MapId Map, Box2 Bounds)> _views = [];

    internal void Add(MapId map, Box2 bounds) => _views.Add((map, bounds));

    internal void Clear() => _views.Clear();

    internal bool CanEmit(MapCoordinates position, float reach)
    {
        // There is no previous view on the first frame or when running headless.
        if (_views.Count == 0)
            return true;

        foreach (var (map, bounds) in _views)
        {
            if (map == position.MapId && bounds.Enlarged(reach).Contains(position.Position))
                return true;
        }

        return false;
    }

    internal static float GetEmitterReach(MCParticleEffectPrototype effect)
    {
        var reach = 0f;
        foreach (var layer in effect.Layers)
        {
            var lifetime = float.Max(0.01f, layer.Lifetime + float.Abs(layer.LifetimeVariation));
            var speed = float.Abs(layer.Speed) + float.Abs(layer.SpeedVariation);
            // Bound the full travel even for a single long frame with no drag.
            var travel = (speed + layer.Acceleration.Length() * lifetime) * lifetime;
            var offset = layer.Offset.Length() + layer.EmissionTravel.Length() + float.Max(0f, layer.Radius);
            var scale = (1f + float.Abs(layer.SizeVariation)) * float.Max(1f, float.Abs(layer.EndScale));
            var radius = layer.Size.Length() * scale * 0.5f;
            reach = float.Max(reach, offset + travel + radius);
        }

        // A trail can start at the emitter's previous position.
        return reach + float.Abs(effect.MaxTrailGap);
    }
}
