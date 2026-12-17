using Content.Client._MC.UI.Controls;
using Content.Client._MC.Weapons.Vali.UI;
using Content.Shared._MC.Armor.Modules.Features.Vali;
using Content.Shared._MC.Weapon.Vali.Ui;
using Content.Shared.Hands.EntitySystems;
using JetBrains.Annotations;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Shared.Utility;

namespace Content.Client._MC.Armor.Modules.Vali;

[UsedImplicitly]
public sealed class MCValiSettingsBui : BoundUserInterface
{
    private static readonly ResPath RadialIcons = new("/Textures/_MC/Actions/radial.rsi");
    private static readonly ResPath ActionIcons = new("/Textures/_MC/Actions/actions.rsi");

    private readonly MCUserInterfaceUtilitiesSystem _utilities;
    private readonly SpriteSystem _sprites;

    private MCIconRadialMenu? _radial;
    private MCWeaponValiSelectedReagentBui? _coveredSelector;

    /// <summary>
    /// Creates the interface that configures an equipped Vali module.
    /// </summary>
    public MCValiSettingsBui(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
        _utilities = EntMan.System<MCUserInterfaceUtilitiesSystem>();
        _sprites = EntMan.System<SpriteSystem>();
    }

    protected override void Open()
    {
        base.Open();

        CoverReagentSelector();
        _radial = this.CreateDisposableControl<MCIconRadialMenu>();
        _radial.OnClose += Close;
        if (State is MCValiUiState state)
        {
            UpdateState(state);
        }
    }

    private void CoverReagentSelector()
    {
        if (PlayerManager.LocalEntity is not { } player)
            return;

        foreach (var item in EntMan.System<SharedHandsSystem>().EnumerateHeld(player))
        {
            if (!UiSystem.TryGetOpenUi<MCWeaponValiSelectedReagentBui>(
                    item, MCWeaponValiSelectReagentUi.Key, out var selector))
                continue;

            _coveredSelector = selector;
            selector.CoverWithArmorSettings();
            return;
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && _coveredSelector is { } selector)
        {
            _coveredSelector = null;
            selector.UncoverFromArmorSettings();
        }
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is not MCValiUiState vali || !IsOpened || _radial is not { } radial)
            return;

        var tierIcon = new SpriteSpecifier.Rsi(RadialIcons, vali.Tier == 2 ? "cboost_t2" : "cboost_t1");
        var tierTooltip = Loc.GetString("mc-module-vali-setting-level", ("tier", vali.Tier), ("cost", vali.Cost));
        var syncIcon = new SpriteSpecifier.Rsi(ActionIcons, vali.SyncInjectionWithBoost ? "cboost_on" : "cboost_off");
        var syncTooltip = Loc.GetString(vali.SyncInjectionWithBoost
            ? "mc-module-vali-injection-on"
            : "mc-module-vali-injection-off");

        radial.ClearIcons();
        AddSetting(radial, MCValiSetting.SwitchTier, tierIcon,
            $"{Loc.GetString("mc-module-vali-switch-tier")}\n{tierTooltip}");
        AddSetting(radial, MCValiSetting.ExtractBlood, new SpriteSpecifier.Rsi(RadialIcons, "cboost_extract"),
            Loc.GetString("mc-module-vali-extract-blood"));
        AddSetting(radial, MCValiSetting.ToggleInjection, syncIcon,
            $"{Loc.GetString("mc-module-vali-toggle-injection")}\n{syncTooltip}");

        if (!radial.IsOpen)
        {
            radial.OpenCenteredAt(_utilities.GetRadialPosition(Owner));
        }
    }

    private void AddSetting(MCIconRadialMenu radial, MCValiSetting setting, SpriteSpecifier.Rsi icon, string tooltip)
    {
        radial.AddIcon(_sprites.Frame0(icon), tooltip).OnPressed += _ =>
        {
            SendMessage(new MCValiSettingMessage(setting));
            radial.Close();
        };
    }
}
