using Content.Shared._MC.Armor.Modules.Core.Components;
using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared.Actions;
using Robust.Shared.Network;

namespace Content.Shared._MC.Armor.Modules.Core;

public sealed class MCArmorModuleActivationSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = null!;
    [Dependency] private readonly MCArmorModuleSharedSystem _armor = null!;
    [Dependency] private readonly MCArmorModuleRelaySystem _relay = null!;
    [Dependency] private readonly INetManager _net = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCArmorModuleActivationComponent,
            MCArmorModuleRelayedEvent<GetItemActionsEvent>>(OnGetActions);
        SubscribeLocalEvent<MCArmorModuleActivationComponent,
            MCArmorModuleRelayedEvent<MCArmorModuleActivateActionEvent>>(OnActivate);
    }

    /// <summary>
    /// Updates the toggled indicator on the action granted by the module.
    /// </summary>
    public void SetToggled(EntityUid module, bool toggled)
    {
        if (TryComp<MCArmorModuleActivationComponent>(module, out var activation))
            _actions.SetToggled(activation.ActionUid, toggled);
    }

    private void OnGetActions(
        Entity<MCArmorModuleActivationComponent> ent,
        ref MCArmorModuleRelayedEvent<GetItemActionsEvent> args)
    {
        if (_net.IsClient)
            return;

        _relay.AddModuleAction(args.Args, ref ent.Comp.ActionUid, ent.Comp.ActionId);
    }

    private void OnActivate(
        Entity<MCArmorModuleActivationComponent> ent,
        ref MCArmorModuleRelayedEvent<MCArmorModuleActivateActionEvent> args)
    {
        var action = args.Args;
        if (_net.IsClient || action.Handled || ent.Comp.ActionUid != action.Action.Owner ||
            _armor.GetUser(ent) != action.Performer)
            return;

        var activate = new MCArmorModuleActivateEvent(action.Performer);
        RaiseLocalEvent(ent, ref activate);
        action.Handled = activate.Handled;
    }
}
