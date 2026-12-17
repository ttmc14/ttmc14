using Content.Shared._MC.Armor.Core.Components;
using Content.Shared._MC.Armor.Core.Events;
using Content.Shared.Inventory;
using Content.Shared.Movement.Systems;

namespace Content.Shared._MC.Armor.Core;

public sealed partial class MCArmorSystem
{
    private void OnGet(Entity<MCArmorComponent> entity, ref MCArmorGetEvent args)
    {
        args.SoftArmor += TryComp<MCModuleEqualizerComponent>(entity, out var equalizer)
            ? equalizer.SoftArmor
            : entity.Comp.Soft;
        args.HardArmor += entity.Comp.Hard;
    }

    private void OnInventoryGetRelayed(Entity<MCArmorComponent> entity, ref InventoryRelayedEvent<MCArmorGetEvent> args)
    {
        OnGet(entity, ref args.Args);
    }

    private static void OnEqualizerSpeed(
        Entity<MCModuleEqualizerComponent> entity,
        ref InventoryRelayedEvent<RefreshMovementSpeedModifiersEvent> args)
    {
        args.Args.ModifySpeed(entity.Comp.SpeedModifier, entity.Comp.SpeedModifier);
    }
}
