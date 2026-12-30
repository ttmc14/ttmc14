using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly.Components;

/// <summary>
/// Tracks how long a xeno retains their resin jelly coating.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoResinJellySystem))]
public sealed partial class MCXenoResinJellyFireproofComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan? Expires;
}
