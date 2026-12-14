using System.Numerics;
using Content.Client._MC.Particles;
using NUnit.Framework;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.Tests._MC.Particles;

[TestFixture]
public sealed class MCParticleVisibilityTest
{
    [Test]
    public void EmitterChecksAllViewsOnItsMapAndForgetsPreviousFrames()
    {
        var views = new MCParticleViews();
        var map = new MapId(1);
        var otherMap = new MapId(2);
        var origin = new MapCoordinates(Vector2.Zero, map);
        var remote = new MapCoordinates(new Vector2(60f, 0f), map);
        var localView = Box2.CenteredAround(origin.Position, new Vector2(10f));
        var remoteView = Box2.CenteredAround(remote.Position, new Vector2(10f));

        Assert.That(views.CanEmit(origin, 0f), Is.True);
        views.Add(map, localView);
        views.Add(otherMap, remoteView);
        Assert.That(views.CanEmit(remote, 1f), Is.False);
        Assert.That(views.CanEmit(new MapCoordinates(remote.Position, otherMap), 1f), Is.True);

        views.Add(map, remoteView);
        Assert.That(views.CanEmit(origin, 0f), Is.True);
        Assert.That(views.CanEmit(remote, 0f), Is.True);
        Assert.That(views.CanEmit(new MapCoordinates(new Vector2(7f, 0f), map), 2f), Is.True);
        Assert.That(views.CanEmit(new MapCoordinates(new Vector2(7f, 0f), map), 1f), Is.False);

        views.Clear();
        views.Add(map, remoteView);
        Assert.That(views.CanEmit(origin, 0f), Is.False);
    }

    [Test]
    public void CullingMatchesRotatedBoundsAcrossViewportEdges()
    {
        var view = Box2.CenteredAround(Vector2.Zero, new Vector2(12f, 8f));
        var size = new Vector2(0.25f, 3.5f);
        for (var degrees = 0; degrees < 180; degrees += 15)
        {
            var angle = Angle.FromDegrees(degrees);
            for (var x = -9; x <= 9; x++)
            {
                for (var y = -7; y <= 7; y++)
                {
                    var position = new Vector2(x, y);
                    var expected = new Box2Rotated(Box2.CenteredAround(position, size), angle, position);
                    var visible = MCParticleOverlay.TryGetVisibleQuad(view, position, size, angle, out var quad);
                    Assert.That(visible, Is.EqualTo(expected.CalcBoundingBox().Intersects(view)),
                        $"Position {position}, rotation {degrees} degrees");
                    if (visible)
                        Assert.That(quad, Is.EqualTo(expected));
                }
            }
        }
    }
}
