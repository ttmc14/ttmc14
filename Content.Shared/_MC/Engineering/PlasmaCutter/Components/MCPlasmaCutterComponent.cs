using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.Engineering.PlasmaCutter.Components;

/// <summary>
/// Identifies a powered plasma cutter and configures its charger and cutting sound.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCPlasmaCutterSystem))]
public sealed partial class MCPlasmaCutterComponent : Component
{
    [DataField]
    public float ChargePerHit = 200f;

    [DataField]
    public SoundSpecifier? CutSound;
}
