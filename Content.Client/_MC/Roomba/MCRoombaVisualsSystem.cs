using Content.Client.Animations;
using Content.Shared._MC.Roomba;

namespace Content.Client._MC.Roomba;

/// <summary>
/// Plays the vacuum effect on a client-side copy without modifying the stored item.
/// </summary>
public sealed class MCRoombaVisualsSystem : EntitySystem
{
    [Dependency] private readonly EntityPickupAnimationSystem _pickup = default!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<MCRoombaPickupEvent>(OnPickup);
    }

    private void OnPickup(MCRoombaPickupEvent args)
    {
        if (!TryGetEntity(args.Item, out var item))
            return;

        _pickup.AnimateEntityPickup(item.Value, GetCoordinates(args.Start), args.End, args.Rotation, shrink: true);
    }
}
