using Robust.Shared.Map;

namespace Content.Shared._MC.Weapons.Range.Effects.Events;

/// <summary>
/// Offers a confirmed muzzle flash to client visual systems before the default sprite is spawned.
/// </summary>
[ByRefEvent]
public record struct GunMuzzleFlashRenderEvent(MapCoordinates Position, Angle Direction)
{
    public bool Handled;
}
