using System;
using Content.Shared.Inventory;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Armor.Modules.Features.Mimir;

public sealed class MCMimirSealSystem : EntitySystem
{
    [Dependency] private readonly InventorySystem _inventory = null!;
    [Dependency] private readonly TagSystem _tags = null!;

    private static readonly ProtoId<TagPrototype> GasMask = "MCGasmask";

    /// <summary>
    /// Returns the fraction of airborne reagents that penetrates the wearer's equipment.
    /// </summary>
    public float GetLeakage(EntityUid wearer)
    {
        if (!_inventory.TryGetSlotEntity(wearer, "head", out var helmet) ||
            !TryComp<MCMimirSealComponent>(helmet, out var headSeal) ||
            !_inventory.TryGetSlotEntity(wearer, "outerClothing", out var armor) ||
            !TryComp<MCMimirSealComponent>(armor, out var bodySeal) ||
            !_inventory.TryGetSlotEntity(wearer, "mask", out var mask) || !_tags.HasTag(mask.Value, GasMask))
            return 1f;

        return MathF.Max(headSeal.Leakage, bodySeal.Leakage);
    }
}
