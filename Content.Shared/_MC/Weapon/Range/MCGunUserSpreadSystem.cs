using Content.Shared._RMC14.Attachable.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Containers;

namespace Content.Shared._MC.Weapon.Range;

/// <summary>
/// Applies spread modifiers from the entity holding a gun or its attached weapon.
/// </summary>
public sealed class MCGunUserSpreadSystem : EntitySystem
{
    [Dependency] private readonly SharedContainerSystem _containers = null!;
    [Dependency] private readonly SharedHandsSystem _hands = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<GunComponent, GunRefreshModifiersEvent>(OnRefresh,
            after: [typeof(MCGunSkilledSystem)]);
    }

    private void OnRefresh(Entity<GunComponent> gun, ref GunRefreshModifiersEvent args)
    {
        if (GetWielder(gun) is not { } user)
            return;

        var spread = new MCGunUserSpreadEvent(args.MinAngle, args.MaxAngle);
        RaiseLocalEvent(user, ref spread);
        args.MinAngle = spread.MinAngle;
        args.MaxAngle = spread.MaxAngle;
    }

    private EntityUid? GetWielder(EntityUid gun)
    {
        while (_containers.TryGetContainingContainer((gun, null), out var container))
        {
            if (_hands.IsHolding(container.Owner, gun))
                return container.Owner;

            if (!TryComp<AttachableHolderComponent>(container.Owner, out var attachment) ||
                attachment.SupercedingAttachable != gun)
            {
                return null;
            }

            gun = container.Owner;
        }

        return null;
    }
}
