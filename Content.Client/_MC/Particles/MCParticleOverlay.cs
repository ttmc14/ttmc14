using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Graphics.RSI;

namespace Content.Client._MC.Particles;

/// <summary>
/// Draws each particle in its assigned world layer and shader pass.
/// </summary>
public sealed class MCParticleOverlay(MCParticleSystem particles, ShaderInstance unshaded) : Overlay
{
    /// <inheritdoc/>
    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowEntities | OverlaySpace.WorldSpaceBelowFOV;

    /// <inheritdoc/>
    protected override void Draw(in OverlayDrawArgs args)
    {
        if (!particles.Enabled)
            return;

        var below = args.Space == OverlaySpace.WorldSpaceBelowEntities;
        if (below)
            particles.Views.Add(args.MapId, args.WorldAABB);

        DrawParticles(args, particles.GetDrawBatch(below, false));

        var bright = particles.GetDrawBatch(below, true);
        if (bright.Count == 0)
            return;

        args.WorldHandle.UseShader(unshaded);
        try
        {
            DrawParticles(args, bright);
        }
        finally
        {
            args.WorldHandle.UseShader(null);
        }
    }

    private void DrawParticles(in OverlayDrawArgs args, IReadOnlyList<int> batch)
    {
        var world = args.WorldHandle;
        var view = args.WorldAABB;

        for (var i = 0; i < batch.Count; i++)
        {
            var particle = particles.GetParticle(batch[i]);
            if (particle.Map != args.MapId)
                continue;

            var layer = particle.Layer;
            var progress = particle.Age / particle.Lifetime;
            var size = layer.Size * (particle.Scale * (1f + (layer.EndScale - 1f) * progress));

            var angle = particle.Rotation + Angle.FromDegrees(layer.Spin * particle.Age);
            if (!TryGetVisibleQuad(view, particle.Position, size, angle, out var quad))
                continue;

            var color = Color.InterpolateBetween(layer.Color, layer.EndColor, progress) * particle.Tint;

            var curve = layer.OpacityOverLife;
            if (curve.Length >= 2)
            {
                var sample = float.Clamp(progress * (curve.Length - 1), 0f, curve.Length - 1f);
                var index = int.Min((int) sample, curve.Length - 2);

                var opacity = curve[index] + (curve[index + 1] - curve[index]) * (sample - index);

                color = color.WithAlpha(color.A * opacity);
            }

            if (particle.Sprite is { } sprite)
            {
                world.DrawTextureRect(GetParticleFrame(sprite, particle.Age), quad, color);
                continue;
            }

            world.DrawRect(quad, color);
        }
    }

    internal static bool TryGetVisibleQuad(in Box2 view, Vector2 position, Vector2 size, Angle angle,
        out Box2Rotated quad)
    {
        var inside = view.Contains(position);
        if (!inside)
        {
            // This square encloses every rotation. Only edge cases need the exact rotated bounds.
            var extent = (float.Abs(size.X) + float.Abs(size.Y)) * 0.5f;
            if (!view.Enlarged(extent).Contains(position))
            {
                quad = default;
                return false;
            }
        }

        quad = new Box2Rotated(Box2.CenteredAround(position, size), angle, position);
        return inside || quad.CalcBoundingBox().Intersects(view);
    }

    private static Texture GetParticleFrame(IRsiStateLike sprite, float age)
    {
        if (!sprite.IsAnimated)
            return sprite.Default;

        var lastFrame = sprite.AnimationFrameCount - 1;
        for (var frame = 0; frame < lastFrame; frame++)
        {
            age -= sprite.GetDelay(frame);

            if (age < 0f)
                return sprite.GetFrame(RsiDirection.South, frame);
        }

        return sprite.GetFrame(RsiDirection.South, lastFrame);
    }
}
