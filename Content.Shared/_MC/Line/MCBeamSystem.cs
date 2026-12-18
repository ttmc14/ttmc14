using System;
using System.Numerics;

namespace Content.Shared._MC.Line;

/// <summary>
/// Builds the same world-space beam layout for persistent links and instantaneous weapon effects.
/// </summary>
public sealed class MCBeamSystem : EntitySystem
{
    /// <summary>
    /// Fits whole and partial sprite segments between the optional muzzle and impact sprites.
    /// The tail offset moves the visual endpoint along the ray without changing its physical length.
    /// </summary>
    /// <returns>Whether the endpoints define a non-empty beam within range.</returns>
    public bool TryCreate(
        Vector2 start,
        Vector2 end,
        float range,
        out MCBeam beam,
        bool head = false,
        bool tail = false,
        float tailOffset = 0f)
    {
        beam = default;
        var delta = end - start;
        var distance = delta.Length();
        if (!float.IsFinite(distance) || distance <= 0 || distance > range)
            return false;

        var direction = delta / distance;
        var bodyStart = head ? 1f : 0f;
        var offset = tail ? tailOffset : 0f;
        var visualLength = distance + offset;
        var length = visualLength - bodyStart - (tail ? 1f : 0f);
        var count = length > 0.01f ? (int) MathF.Ceiling(length) : 0;
        beam = new MCBeam(
            start + direction * 0.5f,
            start + direction * bodyStart,
            start + direction * (MathF.Max(0.5f, distance - 0.5f) + offset),
            direction,
            count,
            count == 0 ? 0f : length / count);
        return true;
    }
}

/// <summary>
/// Sprite centers and spacing of a beam in world coordinates.
/// </summary>
public readonly record struct MCBeam(
    Vector2 Head,
    Vector2 BodyStart,
    Vector2 Tail,
    Vector2 Direction,
    int Count,
    float Step)
{
    /// <summary>
    /// Locates the center of a body sprite by its zero-based index.
    /// </summary>
    /// <returns>The sprite center in world coordinates.</returns>
    public Vector2 GetCenter(int index) => BodyStart + Direction * ((index + 0.5f) * Step);
}
