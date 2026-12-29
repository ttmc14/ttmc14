using Robust.Shared.GameStates;
using Robust.Shared.Map;

namespace Content.Shared._MC.Xeno.Abilities.Wraith.Banish;

/// <summary>
/// Restricts actions while banished and records where the server should return the target.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCXenoBanishSystem))]
public sealed partial class MCXenoBanishedComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public EntityUid User;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public MapCoordinates Position;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public TimeSpan EndTime;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool WasAnchored;
}
