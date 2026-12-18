using Robust.Shared.GameStates;
using Robust.Shared.Map;

namespace Content.Shared._MC.Xeno.Abilities.Royal;

/// <summary>
/// Tracks the ruler's remote view and the window in which burrowed larvae may spawn beside it.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoRoyalCommandSystem))]
public sealed partial class MCXenoRoyalCommandComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? WatchTarget;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? PreviousEyeTarget;

    [ViewVariables(VVAccess.ReadWrite)]
    public MapCoordinates WatchOrigin;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? CallHive;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan CallUntil;
}
