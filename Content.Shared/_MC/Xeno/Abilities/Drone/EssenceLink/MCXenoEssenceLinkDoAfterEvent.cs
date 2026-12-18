using Content.Shared._MC.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Xeno.Abilities.Drone.EssenceLink;

/// <summary>
/// Completes a drone's initial attunement to a nearby hive member.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class MCXenoEssenceLinkDoAfterEvent : MCActionSimpleDoAfterEvent
{
    /// <summary>
    /// Saves the action for validation when attunement completes.
    /// </summary>
    public MCXenoEssenceLinkDoAfterEvent(EntityUid action, EntityManager entities) : base(action, entities)
    {
    }
}
