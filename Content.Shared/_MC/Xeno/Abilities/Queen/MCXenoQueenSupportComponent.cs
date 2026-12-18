using Robust.Shared.GameStates;
using Robust.Shared.Map;

namespace Content.Shared._MC.Xeno.Abilities.Queen;

/// <summary>
/// Tracks the Queen's channeled Bulwark.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoQueenSupportSystem))]
public sealed partial class MCXenoQueenSupportComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? BulwarkAction;

    [ViewVariables(VVAccess.ReadWrite)]
    public MapCoordinates BulwarkCenter;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextBulwarkCost;
}
