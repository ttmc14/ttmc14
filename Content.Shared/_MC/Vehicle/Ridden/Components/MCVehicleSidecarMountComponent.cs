using System.Numerics;
using Content.Shared.DoAfter;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Vehicle.Ridden.Components;

/// <summary>
/// Holds an installed sidecar part and tracks its separate passenger seat.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCVehicleSidecarSystem))]
public sealed partial class MCVehicleSidecarMountComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Part;

    [DataField(required: true)]
    public EntProtoId SeatPrototype;

    /// <summary>
    /// Pixel-aligned seat anchor relative to the south-facing motorbike.
    /// </summary>
    [DataField]
    public Vector2 SeatOffset = new(18f / 32f, -1f / 32f);

    [DataField]
    public float SpeedMultiplier = 1.5f / 1.82f;

    [DataField]
    public TimeSpan RefitDelay = TimeSpan.FromSeconds(3);

    [AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Seat;
}

/// <summary>
/// Completes fitting or removing a sidecar using the item supplied by the interaction.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class MCVehicleSidecarDoAfterEvent : SimpleDoAfterEvent;
