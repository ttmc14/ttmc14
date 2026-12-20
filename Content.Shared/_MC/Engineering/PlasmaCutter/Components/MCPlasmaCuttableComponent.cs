using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Engineering.PlasmaCutter.Components;

/// <summary>
/// Allows an entity to be cut apart with an active plasma cutter.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCPlasmaCutterSystem))]
public sealed partial class MCPlasmaCuttableComponent : Component
{
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(4);

    [DataField]
    public float ChargeCost = 1000f;

    [DataField]
    public EntProtoId? Replacement;
}
