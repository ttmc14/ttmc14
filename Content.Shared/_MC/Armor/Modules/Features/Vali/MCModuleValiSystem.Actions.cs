using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared._MC.Armor.Modules.Features.Vali.Components;
using Content.Shared.Actions;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Armor.Modules.Features.Vali;

public sealed partial class MCModuleValiSystem
{
    private void OnGetAction(Entity<MCModuleValiComponent> entity, ref MCArmorModuleRelayedEvent<GetItemActionsEvent> args)
    {
        foreach (var actionId in ModuleActions)
        {
            var previous = entity.Comp.ActionUids.GetValueOrDefault(actionId);
            var actionUid = previous;

            _mcArmorModuleRelay.AddModuleAction(args.Args, ref actionUid, actionId);

            if (actionUid == previous)
                continue;

            entity.Comp.ActionUids[actionId] = actionUid;
        }
    }

    private void SetActionToggled(MCModuleValiComponent component, EntProtoId prototype, bool toggled)
    {
        if (component.ActionUids.TryGetValue(prototype, out var action))
            _actions.SetToggled(action, toggled);
    }
}
