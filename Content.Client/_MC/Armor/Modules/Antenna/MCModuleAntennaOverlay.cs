using System.Numerics;
using Content.Shared._MC.Armor.Modules.Core.Components;
using Content.Shared._MC.Armor.Modules.Features.Antenna;
using Content.Shared.Inventory;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Containers;
using Robust.Shared.Enums;

namespace Content.Client._MC.Armor.Modules.Antenna;

/// <summary>
/// Draws the local wearer's HM-9 supply destination while it is nearby.
/// </summary>
public sealed class MCModuleAntennaOverlay : Overlay
{
    private const float MarkerRange = 3f;
    private const float MarkerRadius = 0.09f;
    private const float BorderRadius = 0.13f;

    private readonly IEntityManager _entities;
    private readonly IPlayerManager _player;
    private readonly InventorySystem _inventory;
    private readonly SharedContainerSystem _containers;
    private readonly SharedTransformSystem _transform;

    /// <inheritdoc/>
    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    /// <summary>
    /// Resolves the worn module and supply destination from client entity state.
    /// </summary>
    public MCModuleAntennaOverlay(IEntityManager entities, IPlayerManager player)
    {
        _entities = entities;
        _player = player;
        _inventory = entities.System<InventorySystem>();
        _containers = entities.System<SharedContainerSystem>();
        _transform = entities.System<SharedTransformSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (_player.LocalEntity is not { } wearer ||
            !_entities.TryGetComponent<TransformComponent>(wearer, out var wearerTransform) ||
            wearerTransform.MapID != args.MapId ||
            !_inventory.TryGetSlotEntity(wearer, "head", out var helmet) ||
            !_entities.TryGetComponent<MCArmorModularClothingComponent>(helmet, out var armor) ||
            !_containers.TryGetContainer(helmet.Value, armor.ContainerId, out var modules))
        {
            return;
        }

        var wearerPosition = _transform.GetWorldPosition(wearerTransform);
        var handle = args.WorldHandle;
        foreach (var module in modules.ContainedEntities)
        {
            if (!_entities.TryGetComponent<MCModuleAntennaComponent>(module, out var antenna) ||
                antenna.Signal is not { } signal ||
                !_entities.TryGetComponent<TransformComponent>(signal, out var signalTransform) ||
                signalTransform.MapID != args.MapId)
            {
                continue;
            }

            var markerPosition = _transform.GetWorldPosition(signalTransform);
            if (Vector2.DistanceSquared(wearerPosition, markerPosition) > MarkerRange * MarkerRange)
                continue;

            handle.SetTransform(Matrix3x2.Identity);
            handle.UseShader(null);
            handle.DrawCircle(markerPosition, BorderRadius, Color.Black);
            handle.DrawCircle(markerPosition, MarkerRadius, Color.Cyan);
        }
    }
}
