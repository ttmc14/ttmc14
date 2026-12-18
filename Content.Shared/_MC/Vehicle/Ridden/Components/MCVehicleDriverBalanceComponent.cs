using Robust.Shared.GameStates;

namespace Content.Shared._MC.Vehicle.Ridden.Components;

/// <summary>
/// Tracks a rider who must stay capable of controlling a motorbike.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCVehicleRidingSeatSystem))]
public sealed partial class MCVehicleDriverBalanceComponent : Component;
