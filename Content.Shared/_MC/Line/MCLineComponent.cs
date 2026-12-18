using Robust.Shared.GameStates;
using Robust.Shared.Utility;

namespace Content.Shared._MC.Line;

/// <summary>
/// Specifies the sprites used to render a line effect.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCLineSystem))]
public sealed partial class MCLineComponent : Component
{
    [DataField]
    public SpriteSpecifier? Head;

    [DataField]
    public SpriteSpecifier? Body;

    [DataField]
    public SpriteSpecifier? Tail;

    /// <summary>
    /// Distance in tiles to shift the impact sprite along the beam.
    /// </summary>
    [DataField]
    public float TailOffset;
}
