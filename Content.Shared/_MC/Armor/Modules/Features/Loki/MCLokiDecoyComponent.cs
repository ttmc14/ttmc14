using Robust.Shared.GameStates;
using Robust.Shared.Map;

namespace Content.Shared._MC.Armor.Modules.Features.Loki;

/// <summary>
/// Stores the source of a Loki decoy's appearance and schedules its movement.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(MCModuleLokiSystem), Other = AccessPermissions.Read)]
public sealed partial class MCLokiDecoyComponent : Component
{
    [AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Source;

    [AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan FlickerUntil;

    [AutoPausedField, ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan ResumeAt;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityCoordinates? Destination;

    [ViewVariables(VVAccess.ReadWrite)]
    public float Speed;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityCoordinates Origin;

    [DataField]
    public float RoamRadius = 2f;
}
