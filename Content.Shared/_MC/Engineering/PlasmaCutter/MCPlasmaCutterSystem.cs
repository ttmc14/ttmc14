using Content.Shared._MC.Engineering.PlasmaCutter.Components;
using Content.Shared._MC.Power.Battery;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._RMC14.Marines.Skills;
using Content.Shared._RMC14.Xenonids.Plasma;
using Content.Shared.Destructible;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Tools.Components;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Engineering.PlasmaCutter;

public sealed partial class MCPlasmaCutterSystem : EntitySystem
{
    private static readonly EntProtoId<SkillDefinitionComponent> EngineeringSkill = "MCSkillEngineer";

    private static readonly LocId CutterOff = "mc-plasma-cutter-off";
    private static readonly LocId LowCharge = "mc-plasma-cutter-low-charge";
    private static readonly LocId CuttableExamine = "mc-plasma-cutter-cuttable-examine";

    [Dependency] private INetManager _net = null!;
    [Dependency] private MCBatterySystem _battery = null!;
    [Dependency] private MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private MobStateSystem _mobState = null!;
    [Dependency] private SkillsSystem _skills = null!;
    [Dependency] private ItemToggleSystem _toggle = null!;
    [Dependency] private SharedHandsSystem _hands = null!;
    [Dependency] private SharedDestructibleSystem _destructible = null!;
    [Dependency] private SharedDoAfterSystem _doAfter = null!;
    [Dependency] private SharedAudioSystem _audio = null!;
    [Dependency] private SharedPopupSystem _popup = null!;


    [SubscribeLocalEvent]
    private void OnActivateAttempt(Entity<MCPlasmaCutterComponent> entity, ref ItemToggleActivateAttemptEvent args)
    {
        if (_battery.GetCharge(entity.Owner) > 0f)
            return;

        args.Cancelled = true;
        args.Popup = Loc.GetString(LowCharge);
    }

    [SubscribeLocalEvent]
    private void OnMeleeHit(Entity<MCPlasmaCutterComponent> entity, ref MeleeHitEvent args)
    {
        if (_net.IsClient || !args.IsHit || !IsPowered(entity.Owner))
            return;

        foreach (var target in args.HitEntities)
        {
            if (!HasComp<XenoPlasmaComponent>(target) || _mobState.IsDead(target))
                continue;

            _battery.SetCharge(entity.Owner, _battery.GetCharge(entity.Owner) + entity.Comp.ChargePerHit);
            _plasma.DrainPlasma(target, _plasma.GetWeedRegenLimit(target) * 0.2f);
        }
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<Components.MCPlasmaCuttableComponent> entity, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString(CuttableExamine));
    }

    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<Components.MCPlasmaCuttableComponent> entity, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<MCPlasmaCutterComponent>(args.Used, out var cutterComponent))
            return;

        args.Handled = true;

        if (!IsPowered(args.Used))
        {
            _popup.PopupClient(Loc.GetString(CutterOff), args.User, args.User);
            return;
        }

        if (_battery.GetCharge(args.Used) < entity.Comp.ChargeCost)
        {
            _popup.PopupClient(Loc.GetString(LowCharge), args.User, args.User);
            return;
        }

        var skill = _skills.GetSkill(args.User, EngineeringSkill);
        var delay = entity.Comp.Delay * Math.Max(1, 4 - skill);

        var work = new DoAfterArgs(EntityManager,
            args.User,
            delay,
            new MCPlasmaCutDoAfterEvent(),
            entity,
            target: entity,
            used: args.Used)
        {
            NeedHand = true,
            BreakOnMove = true,
            BreakOnDamage = true,
            AttemptFrequency = AttemptFrequency.EveryTick,
            DuplicateCondition = DuplicateConditions.SameEvent,
        };

        if (!_doAfter.TryStartDoAfter(work))
            return;

        var ev = new ToolUseAttemptEvent(args.User, 0f);
        RaiseLocalEvent(args.Used, ev);

        _audio.PlayPredicted(cutterComponent.CutSound, entity, args.User);
    }

    [SubscribeLocalEvent]
    private void OnCutAttempt(Entity<Components.MCPlasmaCuttableComponent> target, ref DoAfterAttemptEvent<MCPlasmaCutDoAfterEvent> args)
    {
        if (!CanFinishCut(target, args.DoAfter.Args))
            args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnCutComplete(Entity<Components.MCPlasmaCuttableComponent> target, ref MCPlasmaCutDoAfterEvent args)
    {
        if (_net.IsClient
            || args.Cancelled
            || args.Handled
            || !CanFinishCut(target, args.Args)
            || args.Used is not { } cutter)
            return;

        var transform = Transform(target);
        var coordinates = transform.Coordinates;
        var rotation = transform.LocalRotation;

        if (!_destructible.DestroyEntity(target))
            return;

        args.Handled = true;

        var charge = _battery.GetCharge(cutter) - target.Comp.ChargeCost;

        _battery.SetCharge(cutter, charge);

        if (charge <= 0f)
            _toggle.TryDeactivate(cutter, args.User, predicted: false);

        if (target.Comp.Replacement is { } replacement)
            SpawnAttachedTo(replacement, coordinates, rotation: rotation);
    }

    private bool CanFinishCut(Entity<Components.MCPlasmaCuttableComponent> target, DoAfterArgs args) =>
        !EntityManager.IsQueuedForDeletion(target)
        && args.Used is { } cutter
        && HasComp<MCPlasmaCutterComponent>(cutter)
        && _hands.GetActiveItem(args.User) == cutter
        && IsPowered(cutter)
        && _battery.GetCharge(cutter) >= target.Comp.ChargeCost;

    private bool IsPowered(EntityUid cutter) =>
        TryComp<ItemToggleComponent>(cutter, out var toggle)
        && _toggle.IsActivated((cutter, toggle));
}
