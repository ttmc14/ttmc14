using System.Numerics;
using Robust.Shared.Utility;

namespace Content.Shared._MC.Particles;

/// <summary>
/// Defines a burst, a stream, or both, and describes the particles they produce in world units.
/// </summary>
[DataDefinition]
public sealed partial class MCParticleLayer
{
    [DataField]
    public List<SpriteSpecifier> Sprites { get; private set; } = [];

    [DataField]
    public int Count { get; private set; } = 1;

    [DataField]
    public float Rate { get; private set; }

    [DataField]
    public float Delay { get; private set; }

    [DataField]
    public float Duration { get; private set; }

    [DataField]
    public float Lifetime { get; private set; } = 0.4f;

    [DataField]
    public float LifetimeVariation { get; private set; }

    [DataField]
    public float Radius { get; private set; }

    [DataField]
    public Vector2 Offset { get; private set; }

    /// <summary>
    /// Displacement of a stream's origin in effect-local coordinates over its emission duration.
    /// </summary>
    [DataField]
    public Vector2 EmissionTravel { get; private set; }

    [DataField]
    public float EmissionAngle { get; private set; }

    [DataField]
    public float Spread { get; private set; } = 360f;

    [DataField]
    public float Speed { get; private set; } = 1f;

    [DataField]
    public float SpeedVariation { get; private set; }

    [DataField]
    public Vector2 Acceleration { get; private set; }

    [DataField]
    public float Drag { get; private set; }

    [DataField]
    public Vector2 Size { get; private set; } = new(0.08f);

    [DataField]
    public float EndScale { get; private set; } = 1f;

    [DataField]
    public float SizeVariation { get; private set; }

    [DataField]
    public float Spin { get; private set; }

    [DataField]
    public float RotationOffset { get; private set; }

    [DataField]
    public float RotationVariation { get; private set; }

    [DataField]
    public bool FaceTravel { get; private set; }

    [DataField]
    public Color Color { get; private set; } = Color.White;

    [DataField]
    public Color EndColor { get; private set; } = Color.White.WithAlpha(0f);

    /// <summary>
    /// Optional alpha multipliers spaced evenly from particle birth to expiry.
    /// </summary>
    [DataField]
    public float[] OpacityOverLife { get; private set; } = [];

    [DataField]
    public bool ApplyTint { get; private set; } = true;

    [DataField]
    public bool BelowEntities { get; private set; }

    [DataField]
    public bool ScaleWithIntensity { get; private set; }

    [DataField]
    public bool Unshaded { get; private set; }
}
