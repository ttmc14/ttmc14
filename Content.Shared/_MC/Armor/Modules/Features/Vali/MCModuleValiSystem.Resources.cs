using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared._MC.Armor.Modules.Features.Vali.Components;
using Content.Shared._MC.Popup;
using Content.Shared._MC.Xeno.Abilities.Gorger;
using Content.Shared._MC.Xeno.Plasma.Systems;

namespace Content.Shared._MC.Armor.Modules.Features.Vali;

public sealed partial class MCModuleValiSystem
{
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;

    private void OnGorgerFeed(
        Entity<MCModuleValiComponent> entity,
        ref MCArmorModuleRelayedEvent<MCGorgerFeedEvent> args)
    {
        if (_net.IsClient || entity.Comp.Resource <= 0 || entity.Comp.Wearer is not { } wearer)
            return;

        var resource = entity.Comp.Resource;
        var amount = float.Min(resource, entity.Comp.GorgerBaseDrain + resource * entity.Comp.GorgerReserveFraction);

        SetResource(entity, resource - amount);

        _plasma.RegenPlasma(args.Args.Gorger, amount * entity.Comp.GorgerPlasmaMultiplier);
        _popup.PopupLocEntServer(wearer, "mc-module-vali-blood-drained");
    }

    private void SetResource(Entity<MCModuleValiComponent> entity, float amount)
    {
        var resource = float.Clamp(amount, 0, entity.Comp.ResourceMax);
        if (float.Abs(entity.Comp.Resource - resource) < 1e-5f)
            return;

        entity.Comp.Resource = resource;
        Dirty(entity);

        RefreshIndicator(entity);
    }

    private void RefreshIndicator(Entity<MCModuleValiComponent> entity)
    {
        if (entity.Comp.Wearer is not { } wearer)
            return;

        var capacity = entity.Comp.ResourceMax;
        var fill = capacity > 0 ? float.Clamp(entity.Comp.Resource / capacity, 0f, 1f) : 0f;

        _indicator.SetModuleFill(wearer, entity, fill);
    }
}
