using System.Numerics;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.Vehicle.Ridden.Components;

/// <summary>
/// Requires working limbs to board a motorbike seat.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCVehicleRidingSeatSystem))]
public sealed partial class MCVehicleRidingSeatComponent : Component
{
    [DataField]
    public bool DriverSeat;

    /// <summary>
    /// Rider position relative to the bike's center for each displayed direction, in world units.
    /// </summary>
    [DataField]
    public Dictionary<Direction, Vector2> RiderOffsets = new();
}
