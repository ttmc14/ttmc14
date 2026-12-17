using Content.Client._MC.UI.Controls;
using Content.Client.Actions;
using Content.Shared._MC.Armor.Modules.Features.Vali.Events;
using Content.Shared._MC.Weapon.Vali;
using Content.Shared._MC.Weapon.Vali.Components;
using Content.Shared._MC.Weapon.Vali.Ui;
using Content.Shared._RMC14.Chemistry.Reagent;
using Content.Shared.Chemistry.Reagent;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client._MC.Weapons.Vali.UI;

public sealed partial class MCWeaponValiSelectedReagentBui : BoundUserInterface
{
    private readonly SpriteSystem _sprite;
    private readonly ActionsSystem _actions;
    private readonly RMCReagentSystem _reagents;
    private readonly MCWeaponValiSystem _vali;
    private readonly MCUserInterfaceUtilitiesSystem _utilities;
    private MCIconRadialMenu? _menu;
    private int _coveringSettings;

    /// <summary>
    /// Creates the reagent selector for a Vali harvester.
    /// </summary>
    public MCWeaponValiSelectedReagentBui(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
        _sprite = EntMan.System<SpriteSystem>();
        _actions = EntMan.System<ActionsSystem>();
        _reagents = EntMan.System<RMCReagentSystem>();
        _vali = EntMan.System<MCWeaponValiSystem>();
        _utilities = EntMan.System<MCUserInterfaceUtilitiesSystem>();
    }

    protected override void Open()
    {
        base.Open();

        var menu = this.CreateWindow<MCIconRadialMenu>();
        _menu = menu;
        PopulateMenu(menu);
        menu.OpenCenteredAt(_utilities.GetRadialPosition(Owner));
    }

    private void PopulateMenu(MCIconRadialMenu menu)
    {
        menu.ClearIcons();
        if (EntMan.TryGetComponent<MCWeaponValiComponent>(Owner, out var component))
        {
            menu.AddIcon(_sprite.Frame0(component.ReagentDefaultIcon))
                .OnButtonDown += _ => SendSelectedReagent();

            foreach (var (reagentId, data) in component.ReagentData)
            {
                if (_vali.GetStoredReagentAmount((Owner, component), reagentId) < component.ReagentUsage)
                    continue;

                var name = _reagents.TryIndex(reagentId, out var reagent) ? reagent.LocalizedName : reagentId.Id;
                menu.AddIcon(_sprite.Frame0(data.Icon), name).OnButtonDown += _ => SendSelectedReagent(reagentId);
            }
        }

        foreach (var action in _actions.GetClientActions())
        {
            if (!action.Comp.Enabled || action.Comp.Icon is not { } icon ||
                _actions.GetEvent(action) is not MCModuleValiConfigureActionEvent)
                continue;

            menu.AddIcon(_sprite.Frame0(icon), Loc.GetString("mc-module-vali-open-settings"))
                .OnPressed += _ => _actions.TriggerAction(action);
            break;
        }
    }

    internal void CoverWithArmorSettings()
    {
        _coveringSettings++;
        if (_menu is { IsOpen: true } menu)
        {
            menu.Visible = false;
        }
    }

    internal void UncoverFromArmorSettings()
    {
        _coveringSettings--;
        if (_coveringSettings == 0 && _menu is { IsOpen: true } menu)
        {
            PopulateMenu(menu);
            menu.Visible = true;
        }
    }

    private void SendSelectedReagent(ProtoId<ReagentPrototype>? reagentId = null)
    {
        SendMessage(new MCWeaponValiSelectReagentMessage(reagentId));
    }
}
