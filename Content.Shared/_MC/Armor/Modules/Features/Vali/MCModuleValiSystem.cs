using Content.Shared._MC.Armor.Modules.Core;
using Content.Shared._MC.Armor.Modules.Core.Components;
using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared._MC.Armor.Modules.Features.Vali.Components;
using Content.Shared._MC.Armor.Modules.Features.Vali.Events;
using Content.Shared._MC.Damage;
using Content.Shared._MC.Mob.Stamina;
using Content.Shared._MC.Weapon.Vali.Events;
using Content.Shared._MC.Xeno.Abilities.Gorger;
using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Armor.Modules.Features.Vali;

public sealed partial class MCModuleValiSystem : EntitySystem
{
    private static readonly EntProtoId ConnectAction = "MCActionModuleValiConnect";
    private static readonly EntProtoId BoostAction = "MCActionModuleValiBoost";
    private static readonly EntProtoId ConfigureAction = "MCActionModuleValiSettings";

    private static readonly EntProtoId[] ModuleActions = [ConnectAction, ConfigureAction, BoostAction];

    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;
    [Dependency] private readonly SharedHandsSystem _hands = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly MobStateSystem _mobState = null!;
    [Dependency] private readonly MCStaminaSystem _stamina = null!;
    [Dependency] private readonly MCArmorModuleSharedSystem _mcArmorModuleShared = null!;
    [Dependency] private readonly MCArmorModuleRelaySystem _mcArmorModuleRelay = null!;
    [Dependency] private readonly MCDamageableSystem _mcDamageable = null!;
    [Dependency] private readonly MCValiIndicatorSystem _indicator = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCModuleValiComponent, MCArmorModuleRelayedEvent<ExaminedEvent>>(OnExamined);
        SubscribeLocalEvent<MCModuleValiComponent, MCArmorModuleRelayedEvent<MCModuleValiConnectActionEvent>>(OnActionConnect);
        SubscribeLocalEvent<MCModuleValiComponent, MCArmorModuleRelayedEvent<MCModuleValiBoostActionEvent>>(OnActionBoost);
        SubscribeLocalEvent<MCModuleValiComponent, MCArmorModuleRelayedEvent<MCModuleValiConfigureActionEvent>>(OnConfigure);
        SubscribeLocalEvent<MCModuleValiComponent, MCArmorModuleRelayedEvent<GetItemActionsEvent>>(OnGetAction);
        SubscribeLocalEvent<MCModuleValiComponent, MCArmorModuleRelayedEvent<MCGorgerFeedEvent>>(OnGorgerFeed);
        SubscribeLocalEvent<MCModuleValiComponent, MCArmorModuleRelayedEvent<RefreshMovementSpeedModifiersEvent>>(OnRefreshSpeed);

        SubscribeLocalEvent<MCModuleValiComponent, MCArmorModuleUserChangedEvent>(OnUserChanged);
        SubscribeLocalEvent<MCModuleValiComponent, EntGotInsertedIntoContainerMessage>(OnInsertedIntoArmor);
        SubscribeLocalEvent<MCModuleValiComponent, EntGotRemovedFromContainerMessage>(OnRemovedFromArmor);
        SubscribeLocalEvent<MCModuleValiComponent, ComponentShutdown>(OnModuleShutdown);
        SubscribeLocalEvent<MCModuleValiComponent, MCValiConnectDoAfterEvent>(OnConnectFinished);

        SubscribeLocalEvent<MCValiWeaponLinkComponent, MCWeaponValiMeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<MCValiWeaponLinkComponent, GotUnequippedHandEvent>(OnLinkedWeaponDropped);
        SubscribeLocalEvent<MCValiWeaponLinkComponent, ComponentShutdown>(OnWeaponLinkShutdown);
    }


    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<MCValiActiveBoostComponent, MCModuleValiComponent>();
        while (query.MoveNext(out var uid, out var active, out var module))
            UpdateBoostedState((uid, module), active);
    }

    private void OnExamined(Entity<MCModuleValiComponent> entity, ref MCArmorModuleRelayedEvent<ExaminedEvent> args)
    {
        var (tier, cost) = GetBoostSettings(entity.Comp);

        using var group = args.Args.PushGroup(nameof(MCModuleValiComponent));

        args.Args.PushMarkup(Loc.GetString("mc-module-vali-examine-resources",
            ("value", float.Round(entity.Comp.Resource, 2)),
            ("max", float.Round(entity.Comp.ResourceMax, 2))));
        args.Args.PushMarkup(Loc.GetString("mc-module-vali-setting-level", ("tier", tier), ("cost", cost)));
    }

    private void OnUserChanged(Entity<MCModuleValiComponent> entity, ref MCArmorModuleUserChangedEvent args)
    {
        if (_net.IsServer)
            SetWearer(entity, args.NewUser);
    }

    private void OnInsertedIntoArmor(Entity<MCModuleValiComponent> entity, ref EntGotInsertedIntoContainerMessage args)
    {
        if (_net.IsServer)
            SetWearer(entity, _mcArmorModuleShared.GetUser(entity));
    }

    private void OnRemovedFromArmor(Entity<MCModuleValiComponent> entity, ref EntGotRemovedFromContainerMessage args)
    {
        if (_net.IsClient
            || !TryComp<MCArmorModularClothingComponent>(args.Container.Owner, out var armor)
            || args.Container.ID != armor.ContainerId)
            return;

        SetWearer(entity, null);
    }

    private void OnModuleShutdown(Entity<MCModuleValiComponent> entity, ref ComponentShutdown args)
    {
        if (_net.IsServer)
            SetWearer(entity, null);
    }

    private void SetWearer(Entity<MCModuleValiComponent> entity, EntityUid? wearer)
    {
        var previous = entity.Comp.Wearer;
        if (previous == wearer)
            return;

        entity.Comp.Wearer = wearer;

        if (previous is { } oldWearer)
        {
            StopUsingModule(entity, oldWearer);
            _indicator.SetModuleFill(oldWearer, entity, null);
        }

        RefreshIndicator(entity);
    }

    private void StopUsingModule(Entity<MCModuleValiComponent> entity, EntityUid? user)
    {
        var connection = entity.Comp.PendingConnection;

        entity.Comp.PendingConnection = null;

        _doAfter.Cancel(connection);

        DisconnectWeapon(entity);
        StopBoost(entity, user);

        if (user is not { } wearer)
            return;

        var ev = new MCValiSettingsClosedEvent(wearer);
        RaiseLocalEvent(entity, ref ev);
    }

    private bool CanHandleAction(Entity<MCModuleValiComponent> entity, BaseActionEvent args, EntProtoId prototype) =>
        _net.IsServer
        && !args.Handled
        && entity.Comp.ActionUids.GetValueOrDefault(prototype) == args.Action.Owner
        && entity.Comp.Wearer == args.Performer;
}
