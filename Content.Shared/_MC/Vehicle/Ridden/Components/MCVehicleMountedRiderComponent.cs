using Robust.Shared.GameStates;
using Robust.Shared.Physics;

namespace Content.Shared._MC.Vehicle.Ridden.Components;

/// <summary>
/// Saves a motorbike rider's previous body type while the seat controls their position.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCVehicleRidingSeatSystem))]
public sealed partial class MCVehicleMountedRiderComponent : Component
{
    [AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public BodyType PreviousBodyType;
}
