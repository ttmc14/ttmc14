using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared._MC.Armor.Modules.Features.Vali.Components;
using Content.Shared._MC.Armor.Modules.Features.Vali.Events;
using Content.Shared.FixedPoint;

namespace Content.Shared._MC.Armor.Modules.Features.Vali;

public sealed partial class MCModuleValiSystem
{
    private void OnConfigure(
        Entity<MCModuleValiComponent> entity,
        ref MCArmorModuleRelayedEvent<MCModuleValiConfigureActionEvent> relayed)
    {
        var args = relayed.Args;
        if (!CanHandleAction(entity, args, ConfigureAction))
            return;

        args.Handled = true;
        var ev = new MCValiSettingsRequestedEvent(args.Performer);
        RaiseLocalEvent(entity, ref ev);
    }

    internal bool IsWearer(EntityUid module, EntityUid user)
    {
        return TryComp<MCModuleValiComponent>(module, out var comp) && comp.Wearer == user;
    }

    internal (int Tier, int Cost) GetBoostSettings(EntityUid module)
    {
        return TryComp<MCModuleValiComponent>(module, out var comp) ? GetBoostSettings(comp) : default;
    }

    private static (int Tier, int Cost) GetBoostSettings(MCModuleValiComponent comp)
    {
        return (comp.Overcharged ? 2 : 1, GetBoostProfile(comp).BloodCost);
    }

    internal void SwitchBoostTier(EntityUid module)
    {
        if (TryComp<MCModuleValiComponent>(module, out var comp))
        {
            comp.Overcharged = !comp.Overcharged;
            Dirty(module, comp);
        }
    }

    internal bool HasResource(EntityUid module, FixedPoint2 amount)
    {
        return TryComp<MCModuleValiComponent>(module, out var comp) && comp.Resource >= amount.Float();
    }

    internal void SpendResource(EntityUid module, FixedPoint2 amount)
    {
        if (TryComp<MCModuleValiComponent>(module, out var comp))
        {
            SetResource((module, comp), comp.Resource - amount.Float());
        }
    }
}
