using Content.Shared.Inventory;

namespace Content.Shared._MC.Xeno.Hud;

/// <summary>
/// Checks whether an observer is wearing a xenomorph HUD visor.
/// </summary>
public sealed partial class MCXenoHudVisorSystem : EntitySystem
{
    private const string EyesSlot = "eyes";

    [Dependency] private InventorySystem _inventory = null!;

    /// <summary>
    /// Returns whether the observer has a xenomorph visor equipped in their eyes slot.
    /// </summary>
    public bool IsWearingVisor(EntityUid? observer)
    {
        return observer is { } uid &&
               _inventory.TryGetSlotEntity(uid, EyesSlot, out var visor) &&
               HasComp<MCXenoHudVisorComponent>(visor);
    }
}
