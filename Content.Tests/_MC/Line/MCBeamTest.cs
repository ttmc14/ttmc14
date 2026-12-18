using System.Numerics;
using Content.Shared._MC.Line;
using NUnit.Framework;

namespace Content.Tests._MC.Line;

[TestFixture]
public sealed class MCBeamTest
{
    private static readonly float[] ShortDistances = [0.25f, 0.5f, 0.75f, 1f];

    /// <summary>
    /// Checks the impact sprite moves along the ray even when the head and tail overlap.
    /// </summary>
    [TestCaseSource(nameof(ShortDistances))]
    public void TailOffsetAppliesAtPointBlankRange(float distance)
    {
        var beams = new MCBeamSystem();
        var start = new Vector2(2, 3);
        var end = start - Vector2.UnitY * distance;
        Assert.That(beams.TryCreate(start, end, 1, out var plain, true, true), Is.True);
        Assert.That(beams.TryCreate(start, end, 1, out var laser, true, true, 0.25f), Is.True);
        Assert.That(laser.Tail, Is.EqualTo(plain.Tail - Vector2.UnitY * 0.25f));
        Assert.That(laser.Head, Is.EqualTo(plain.Head));
        Assert.That(laser.Count, Is.Zero);
    }

    /// <summary>
    /// Checks that shifting the impact preserves beam continuity and the physical range limit.
    /// </summary>
    [Test]
    public void TailOffsetExtendsOnlyTheRenderedBeam()
    {
        var beams = new MCBeamSystem();
        var end = new Vector2(3, 4);
        Assert.That(beams.TryCreate(Vector2.Zero, end, 5, out var plain, true, true), Is.True);
        Assert.That(beams.TryCreate(Vector2.Zero, end, 5, out var laser, true, true, 0.25f), Is.True);
        Assert.That(Vector2.Distance(plain.Tail, laser.Tail), Is.EqualTo(0.25f).Within(0.001f));
        var lastEdge = laser.GetCenter(laser.Count - 1) + laser.Direction * (laser.Step / 2);
        Assert.That(Vector2.Distance(lastEdge, laser.Tail), Is.EqualTo(0.5f).Within(0.001f));
        Assert.That(beams.TryCreate(Vector2.Zero, end, 4, out _), Is.False);
        Assert.That(beams.TryCreate(end, end, 5, out _), Is.False);
    }
}
