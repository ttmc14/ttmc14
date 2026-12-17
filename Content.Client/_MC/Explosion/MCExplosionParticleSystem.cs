using Content.Client._MC.Particles;
using Content.Shared._MC.Explosion;
using Content.Shared.Maps;
using Robust.Client.ResourceManagement;
using Robust.Client.Utility;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using SixLabors.ImageSharp.PixelFormats;

using Image = SixLabors.ImageSharp.Image;
using Vector3 = System.Numerics.Vector3;

namespace Content.Client._MC.Explosion;

internal sealed class MCExplosionParticleSystem : EntitySystem
{
    [Dependency] private readonly IPrototypeManager _prototypes = null!;
    [Dependency] private readonly IResourceCache _resources = null!;
    [Dependency] private readonly ITileDefinitionManager _tiles = null!;

    [Dependency] private readonly MCParticleSystem _particles = null!;

    private readonly Dictionary<int, Color> _tints = [];

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);

        SubscribeNetworkEvent<MCExplosionParticlesEvent>(OnExplosion);
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<ContentTileDefinition>())
            _tints.Clear();
    }

    private void OnExplosion(MCExplosionParticlesEvent message)
    {
        var args = message.Data;

        if (!_particles.Enabled
            || !_prototypes.TryIndex(args.Profile, out var profile)
            || !profile.Surfaces.TryGetValue(args.SurfaceKind, out var set))
            return;

        var intensity = float.Clamp(args.Radius / 5f, 0.57f, 2.4f);

        if (set.Wave is { } wave)
        {
            var waveIntensity = float.Sqrt(intensity);
            foreach (var point in args.Wave)
            {
                var outward = (point.Position - args.Position.Position).ToWorldAngle();
                var position = new MapCoordinates(point.Position, args.Position.MapId);

                _particles.PlaySecondary(wave, position, outward, waveIntensity, point.Delay);
            }
        }

        foreach (var rule in set.Effects)
        {
            if (!rule.MatchesRadius(args.Radius))
                continue;

            var tint = Color.White;
            if (rule.UseTileTint && !TryGetTileTint(args.Surface, out tint))
                continue;

            _particles.Play(rule.Effect, args.Position, tint: tint, intensity: intensity);
        }
    }

    private bool TryGetTileTint(int? surface, out Color tint)
    {
        tint = default;
        if (surface is not { } id)
            return false;

        if (_tints.TryGetValue(id, out tint))
            return true;

        if (!_tiles.TryGetDefinition(id, out var definition) || definition is not ContentTileDefinition tile)
            return false;

        tint = SampleTile(tile);
        _tints.Add(id, tint);
        return true;
    }

    private Color SampleTile(ContentTileDefinition tile)
    {
        if (tile.Sprite is not { } path || !_resources.TryContentFileRead(path, out var stream))
            return Color.White;

        using (stream)
        using (var image = Image.Load<Rgba32>(stream))
        {
            var sum = Vector3.Zero;
            var weight = 0f;

            foreach (var pixel in image.GetPixelSpan())
            {
                var alpha = pixel.A / 255f;
                sum += new Vector3(pixel.R, pixel.G, pixel.B) * alpha;
                weight += alpha;
            }

            if (weight <= 0f)
                return Color.White;

            var average = sum / (255f * weight);
            var visible = Vector3.Lerp(average, Vector3.One, 0.27f);

            return new Color(visible.X, visible.Y, visible.Z);
        }
    }
}
