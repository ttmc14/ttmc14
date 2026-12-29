using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Vehicle.Unmanned.Events;

/// <summary>
/// Binds timed servicing to the mount and the item it contained when the work began.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class MCUnmannedServiceEvent : DoAfterEvent
{
    [DataField]
    public string Slot = string.Empty;

    [DataField]
    public NetEntity? Payload;

    /// <inheritdoc/>
    public override DoAfterEvent Clone() => new MCUnmannedServiceEvent { Slot = Slot, Payload = Payload };
}
