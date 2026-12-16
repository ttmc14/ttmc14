using Content.Shared._MC.Armor.Modules.Features.Injector.Events;
using Content.Shared._MC.Armor.Modules.Features.Vali.Components;
using Content.Shared._MC.Armor.Modules.Features.Vali.Events;
using Content.Shared._MC.Popup;
using Content.Shared.ActionBlocker;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Robust.Shared.Network;

namespace Content.Shared._MC.Armor.Modules.Features.Vali;

public sealed partial class MCValiSettingsSystem : EntitySystem
{
    [Dependency] private readonly ActionBlockerSystem _blocker = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCModuleValiSystem _vali = null!;
    [Dependency] private readonly OpenableSystem _openable = null!;
    [Dependency] private readonly SharedHandsSystem _hands = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;
    [Dependency] private readonly SharedSolutionContainerSystem _solutions = null!;
    [Dependency] private readonly SharedUserInterfaceSystem _ui = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCValiSettingsComponent, MCValiSettingsRequestedEvent>(OnSettingsRequested);
        SubscribeLocalEvent<MCValiSettingsComponent, MCValiSettingsClosedEvent>(OnSettingsClosed);
        SubscribeLocalEvent<MCValiSettingsComponent, BoundUIOpenedEvent>(OnSettingsOpened);
        SubscribeLocalEvent<MCValiSettingsComponent, MCValiSettingMessage>(OnSetting);
        SubscribeLocalEvent<MCValiSettingsComponent, MCValiExtractBloodDoAfterEvent>(OnExtractionFinished);
        SubscribeLocalEvent<MCValiSettingsComponent, MCValiBoostStartingEvent>(OnBoostStarting);
    }

    private void OnSettingsRequested(Entity<MCValiSettingsComponent> entity, ref MCValiSettingsRequestedEvent args)
    {
        if (!_net.IsClient && CanUseSettings(entity, args.User))
        {
            _ui.TryOpenUi(entity.Owner, MCValiUi.Key, args.User);
        }
    }

    private void OnSettingsClosed(Entity<MCValiSettingsComponent> entity, ref MCValiSettingsClosedEvent args)
    {
        if (_net.IsClient)
            return;

        var extraction = entity.Comp.PendingExtraction;
        entity.Comp.PendingExtraction = null;
        _doAfter.Cancel(extraction);
        _ui.CloseUi(entity.Owner, MCValiUi.Key, args.User);
    }

    private void OnSettingsOpened(Entity<MCValiSettingsComponent> entity, ref BoundUIOpenedEvent args)
    {
        if (_net.IsClient || !Equals(args.UiKey, MCValiUi.Key))
            return;

        if (!CanUseSettings(entity, args.Actor))
        {
            _ui.CloseUi(entity.Owner, MCValiUi.Key, args.Actor);
            return;
        }

        RefreshSettings(entity);
    }

    private void OnSetting(Entity<MCValiSettingsComponent> entity, ref MCValiSettingMessage args)
    {
        var user = args.Actor;
        if (_net.IsClient || !CanUseSettings(entity, user))
            return;

        switch (args.Setting)
        {
            case MCValiSetting.SwitchTier:
                _vali.SwitchBoostTier(entity);
                var (tier, cost) = _vali.GetBoostSettings(entity);
                _popup.PopupEntServer(Loc.GetString("mc-module-vali-setting-level", ("tier", tier), ("cost", cost)),
                    user);
                break;

            case MCValiSetting.ToggleInjection:
                entity.Comp.SyncInjectionWithBoost = !entity.Comp.SyncInjectionWithBoost;
                _popup.PopupLocEntServer(user, entity.Comp.SyncInjectionWithBoost
                    ? "mc-module-vali-injection-on"
                    : "mc-module-vali-injection-off");
                break;

            case MCValiSetting.ExtractBlood:
                StartExtraction(entity, user);
                return;

            default:
                return;
        }

        RefreshSettings(entity);
    }

    private void OnBoostStarting(Entity<MCValiSettingsComponent> entity, ref MCValiBoostStartingEvent args)
    {
        if (_net.IsClient || !entity.Comp.SyncInjectionWithBoost)
            return;

        var injection = new MCModuleInjectionRequestedEvent(args.User);
        RaiseLocalEvent(entity.Owner, ref injection);
    }

    private bool CanUseSettings(EntityUid entity, EntityUid user)
    {
        return _vali.IsWearer(entity, user) && _blocker.CanInteract(user, entity);
    }

    private void RefreshSettings(Entity<MCValiSettingsComponent> entity)
    {
        var (tier, cost) = _vali.GetBoostSettings(entity);
        _ui.SetUiState(entity.Owner, MCValiUi.Key, new MCValiUiState(tier, cost, entity.Comp.SyncInjectionWithBoost));
    }
}
