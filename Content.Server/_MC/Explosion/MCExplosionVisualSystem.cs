using System.Linq;
using System.Numerics;
using Content.Server.Decals;
using Content.Shared._MC.Explosion;
using Content.Shared._MC.Particles;
using Content.Shared.Decals;
using Content.Shared.Maps;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._MC.Explosion;

internal sealed class MCExplosionVisualSystem : EntitySystem
{
    private const int MaxWavePoints = 36;

    private static readonly ProtoId<DecalPrototype>[] CenterMarks =
        ["RMCScorch1", "RMCScorch2", "RMCScorch3", "RMCScorch4"];
    private static readonly ProtoId<DecalPrototype>[] SmallMarks =
        ["RMCScorchSmall1", "RMCScorchSmall2", "RMCScorchSmall3"];

    [Dependency] private readonly DecalSystem _decals = null!;
    [Dependency] private readonly IMapManager _maps = null!;
    [Dependency] private readonly SharedMapSystem _map = null!;
    [Dependency] private readonly MCExplosionSourceSystem _sources = null!;
    [Dependency] private readonly MCSharedParticleSystem _particles = null!;
    [Dependency] private readonly IRobustRandom _random = null!;
    [Dependency] private readonly ITileDefinitionManager _tiles = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCExplosionCreatedEvent>(OnExplosion);
    }

    private void OnExplosion(ref MCExplosionCreatedEvent args)
    {
        int? surface = null;
        var surfaceKind = MCExplosionSurface.Dust;
        if (_maps.TryFindGridAt(args.Epicenter, out var gridUid, out var grid))
        {
            var center = _transform.ToCoordinates(gridUid, args.Epicenter);
            if (_map.TryGetTileRef(gridUid, grid, center, out var tile) && !tile.Tile.IsEmpty)
            {
                surface = tile.Tile.TypeId;
                if (_tiles.TryGetDefinition(tile.Tile.TypeId, out var definition) &&
                    definition is ContentTileDefinition contentTile)
                {
                    surfaceKind = contentTile.ExplosionSurface;
                }

                AddScorchMarks(center, args.Radius);
            }
        }

        if (args.Directional is { } directional)
        {
            _particles.Play(directional.Effect, args.Epicenter, directional.Direction);
            if (args.Radius < directional.RadialMinimumRadius)
                return;
        }

        if (_sources.IsWater(args.Epicenter))
        {
            surfaceKind = MCExplosionSurface.Water;
        }

        var data = new MCExplosionParticleData(
            args.Epicenter, args.Profile, args.Radius, surface, surfaceKind, SampleWave(args));
        var range = Math.Clamp(args.Radius + 12f, 32f, 128f);
        RaiseNetworkEvent(new MCExplosionParticlesEvent(data), Filter.Empty().AddInRange(args.Epicenter, range));
    }

    private List<MCExplosionWavePoint> SampleWave(in MCExplosionCreatedEvent args)
    {
        if (args.Radius < 5)
            return [];

        var wave = new List<MCExplosionWavePoint>(MaxWavePoints);
        var stride = Math.Max(1, (args.Radius - 1) / 6);
        for (var ring = stride + 1; ring < args.Radius; ring += stride)
        {
            var delay = 0.08f + 0.36f * ring / args.Radius;
            foreach (var flood in args.Grids)
            {
                if (!flood.TileLists.TryGetValue(ring, out var tiles) || tiles.Count == 0)
                    continue;

                var samples = Math.Min(6, tiles.Count);
                var start = _random.Next(tiles.Count);
                for (var i = 0; i < samples; i++)
                {
                    var tile = tiles[(start + i * tiles.Count / samples) % tiles.Count];
                    var pos = _map.GridTileToWorldPos(flood.Grid, flood.Grid.Comp, tile);
                    wave.Add(new MCExplosionWavePoint(pos, delay));
                    if (wave.Count == MaxWavePoints)
                        return wave;
                }
            }
        }

        return wave;
    }

    private void AddScorchMarks(EntityCoordinates center, int radius)
    {
        if (radius < 2)
            return;

        var count = Math.Clamp(radius / 2, 1, 8);
        var scatter = Math.Min(radius * 0.35f, 3f);
        for (var i = 0; i < count; i++)
        {
            var point = i == 0 ? center : center.Offset(_random.NextAngle().ToVec() * _random.NextFloat(0.5f, scatter));
            var origin = point.Offset(new Vector2(-0.5f));
            if (_decals.GetDecalsInRange(origin.EntityId, origin.Position, 0.5f, IsScorchMark).Count > 0)
                continue;

            var choices = i == 0 && radius >= 5 ? CenterMarks : SmallMarks;
            _decals.TryAddDecal(_random.Pick(choices), origin, out _, rotation: _random.NextAngle(), cleanable: true);
        }
    }

    private static bool IsScorchMark(Decal decal)
    {
        return CenterMarks.Contains(decal.Id) || SmallMarks.Contains(decal.Id);
    }
}
