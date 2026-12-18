using Content.Shared._MC.Smoke.Systems;
using Content.Shared._MC.StatusEffects.Stun;
using Content.Shared._MC.Xeno.Abilities.Boiler.CreateBomb;
using Content.Shared._MC.Xeno.Abilities.General.Corrosion;
using Content.Shared._MC.Xeno.Construction;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._RMC14.Xenonids.Acid;
using Content.Shared.Actions;
using Content.Shared.CombatMode;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.StepTrigger.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Constructions.ResinTrap;

public sealed class MCXenoResinTrapSystem : EntitySystem
{
    private const string HuggerSlot = "hugger";
    private static readonly EntProtoId Trap = "MCXenoResinTrap";
    private static readonly EntProtoId WeakAcid = "MCXenoResinTrapWeakAcid";
    private static readonly EntProtoId Acid = "MCXenoResinTrapAcid";
    private static readonly EntProtoId StrongAcid = "MCXenoResinTrapStrongAcid";

    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly MCSmokeSystem _smoke = null!;
    [Dependency] private readonly MCStunSystem _stun = null!;
    [Dependency] private readonly MCXenoConstructionSystem _construction = null!;
    [Dependency] private readonly MCXenoGlobSystem _globs = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly MobStateSystem _mobState = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = null!;
    [Dependency] private readonly SharedCombatModeSystem _combat = null!;
    [Dependency] private readonly SharedContainerSystem _containers = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly SharedHandsSystem _hands = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly SharedMapSystem _map = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoResinTrapBuilderComponent, MCXenoResinTrapActionEvent>(OnBuild);
        SubscribeLocalEvent<MCXenoResinTrapComponent, InteractHandEvent>(OnInteract);
        SubscribeLocalEvent<MCXenoResinTrapComponent, InteractUsingEvent>(OnInsertHugger);
        SubscribeLocalEvent<MCXenoResinTrapComponent, EntRemovedFromContainerMessage>(OnHuggerRemoved);
        SubscribeLocalEvent<MCXenoResinTrapComponent, MCXenoResinTrapFillEvent>(OnFill);
        SubscribeLocalEvent<MCXenoResinTrapComponent, StepTriggeredOnEvent>(OnStep);
        SubscribeLocalEvent<MCXenoResinTrapComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<MCXenoResinTrapComponent, EntityTerminatingEvent>(OnTerminating);
    }

    private void OnBuild(Entity<MCXenoResinTrapBuilderComponent> builder, ref MCXenoResinTrapActionEvent args)
    {
        if (args.Handled)
            return;

        var coordinates = Transform(builder).Coordinates;
        if (!_construction.CanPlace(builder, coordinates, out var error, needsWeeds: true))
        {
            _popup.PopupClient(Loc.GetString(error), builder, builder);
            return;
        }

        const int cost = 200;
        if (!_plasma.HasPlasma(builder, cost))
        {
            _popup.PopupClient(Loc.GetString("mc-xeno-resin-trap-no-plasma"), builder, builder);
            return;
        }

        args.Handled = true;
        if (_net.IsClient)
            return;

        _plasma.RemovePlasma(builder.Owner, cost);
        var trap = Spawn(Trap, coordinates);
        _hive.SetSameHive(builder.Owner, trap);
        _popup.PopupEntity(Loc.GetString("mc-xeno-resin-trap-placed"), builder, builder);
    }

    private void OnInteract(Entity<MCXenoResinTrapComponent> trap, ref InteractHandEvent args)
    {
        if (args.Handled || _combat.IsInCombatMode(args.User) || !_hive.FromSameHive(trap.Owner, args.User))
            return;

        if (trap.Comp.Charge == MCXenoResinTrapCharge.Hugger)
        {
            args.Handled = true;
            if (_net.IsServer)
                ReleaseHugger(trap, args.User);

            return;
        }

        if (trap.Comp.Charge != MCXenoResinTrapCharge.Empty ||
            !TryGetCharge(args.User, out var charge, out var payload))
        {
            return;
        }

        args.Handled = true;
        if (charge is MCXenoResinTrapCharge.AcidGas or MCXenoResinTrapCharge.NeuroGas)
        {
            if (_net.IsServer)
                SetCharge(trap, charge, payload);

            return;
        }

        var doAfter = new DoAfterArgs(EntityManager, args.User, TimeSpan.FromSeconds(2),
            new MCXenoResinTrapFillEvent(), trap, trap)
        {
            BreakOnMove = true,
            RequireCanInteract = true,
        };
        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnFill(Entity<MCXenoResinTrapComponent> trap, ref MCXenoResinTrapFillEvent args)
    {
        if (_net.IsClient || args.Handled || args.Cancelled || trap.Comp.Charge != MCXenoResinTrapCharge.Empty ||
            !_hive.FromSameHive(trap.Owner, args.User) || !_interaction.InRangeUnobstructed(args.User, trap.Owner))
        {
            return;
        }

        if (!TryGetCharge(args.User, out var charge, out var payload))
            return;

        args.Handled = true;
        SetCharge(trap, charge, payload);
    }

    private bool TryGetCharge(EntityUid user, out MCXenoResinTrapCharge charge, out EntProtoId payload)
    {
        if (_globs.TryGetShroudId(user, out payload))
        {
            charge = payload.Id.Contains("Acid", StringComparison.Ordinal)
                ? MCXenoResinTrapCharge.AcidGas
                : MCXenoResinTrapCharge.NeuroGas;
            return true;
        }

        foreach (var action in _actions.GetActions(user))
        {
            var strength = _actions.GetEvent(action) switch
            {
                MCXenoCorrodeActionEvent corrosion => corrosion.Strength,
                XenoCorrosiveAcidEvent corrosion => corrosion.Strength,
                _ => (XenoAcidStrength?) null,
            };

            switch (strength)
            {
                case XenoAcidStrength.Weak:
                    charge = MCXenoResinTrapCharge.WeakAcid;
                    payload = WeakAcid;
                    return true;
                case XenoAcidStrength.Normal:
                    charge = MCXenoResinTrapCharge.Acid;
                    payload = Acid;
                    return true;
                case XenoAcidStrength.Strong:
                    charge = MCXenoResinTrapCharge.StrongAcid;
                    payload = StrongAcid;
                    return true;
            }
        }

        charge = MCXenoResinTrapCharge.Empty;
        return false;
    }

    private void OnInsertHugger(Entity<MCXenoResinTrapComponent> trap, ref InteractUsingEvent args)
    {
        if (_net.IsClient || args.Handled || trap.Comp.Charge != MCXenoResinTrapCharge.Empty ||
            !HasComp<MCXenoResinTrapPassengerComponent>(args.Used) || _mobState.IsDead(args.Used) ||
            !_hive.FromSameHive(trap.Owner, args.User) || !_hive.FromSameHive(trap.Owner, args.Used))
        {
            return;
        }

        var slot = _containers.EnsureContainer<ContainerSlot>(trap, HuggerSlot);
        if (!_hands.TryDropIntoContainer(args.User, args.Used, slot))
            return;

        SetCharge(trap, MCXenoResinTrapCharge.Hugger);
        args.Handled = true;
    }

    private void OnHuggerRemoved(Entity<MCXenoResinTrapComponent> trap, ref EntRemovedFromContainerMessage args)
    {
        if (_net.IsServer && args.Container.ID == HuggerSlot && !TerminatingOrDeleted(trap))
            SetCharge(trap, MCXenoResinTrapCharge.Empty);
    }

    private void OnStep(Entity<MCXenoResinTrapComponent> trap, ref StepTriggeredOnEvent args)
    {
        if (_net.IsClient || trap.Comp.Charge == MCXenoResinTrapCharge.Empty ||
            !HasComp<HumanoidAppearanceComponent>(args.Tripper) || _mobState.IsDead(args.Tripper) ||
            _hive.FromSameHive(trap.Owner, args.Tripper))
        {
            return;
        }

        _stun.Paralyze(args.Tripper, TimeSpan.FromSeconds(4));
        Discharge(trap);
    }

    private void OnTerminating(Entity<MCXenoResinTrapComponent> trap, ref EntityTerminatingEvent args)
    {
        var transform = Transform(trap);
        if (_net.IsServer && transform.GridUid is { } grid && !TerminatingOrDeleted(grid))
            Discharge(trap);
    }

    private void ReleaseHugger(Entity<MCXenoResinTrapComponent> trap, EntityUid? recipient = null)
    {
        if (!_containers.TryGetContainer(trap, HuggerSlot, out var slot) ||
            slot is not ContainerSlot { ContainedEntity: { } hugger })
        {
            return;
        }

        if (!_containers.Remove(hugger, slot, force: true))
            return;

        if (recipient is { } user && !_mobState.IsDead(hugger))
            _hands.TryPickupAnyHand(user, hugger);
    }

    private void Discharge(Entity<MCXenoResinTrapComponent> trap)
    {
        var charge = trap.Comp.Charge;
        var payload = trap.Comp.Payload;
        if (!TerminatingOrDeleted(trap))
            SetCharge(trap, MCXenoResinTrapCharge.Empty);

        if (charge == MCXenoResinTrapCharge.Hugger)
        {
            ReleaseHugger(trap);
            return;
        }

        if (payload is not { } prototype)
            return;

        if (charge is MCXenoResinTrapCharge.AcidGas or MCXenoResinTrapCharge.NeuroGas)
        {
            _smoke.Setup(Transform(trap).Coordinates, 2, prototype, trap.Owner);
            return;
        }

        SpillAcid(trap, prototype);
    }

    private void SpillAcid(EntityUid trap, EntProtoId prototype)
    {
        var transform = Transform(trap);
        if (transform.GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var mapGrid))
            return;

        var center = _map.TileIndicesFor(grid, mapGrid, transform.Coordinates);
        for (var x = -1; x <= 1; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                var indices = center + new Vector2i(x, y);
                if (!_map.TryGetTileRef(grid, mapGrid, indices, out var tile) || tile.Tile.IsEmpty)
                    continue;

                var coordinates = _map.GridTileToLocal(grid, mapGrid, indices);
                if ((x != 0 || y != 0) && !_interaction.InRangeUnobstructed(trap, coordinates, 2f))
                    continue;

                var puddle = Spawn(prototype, coordinates);
                _hive.SetSameHive(trap, puddle);
            }
        }
    }

    private void SetCharge(
        Entity<MCXenoResinTrapComponent> trap,
        MCXenoResinTrapCharge charge,
        EntProtoId? payload = null)
    {
        trap.Comp.Charge = charge;
        trap.Comp.Payload = payload;
        _appearance.SetData(trap, MCXenoResinTrapVisuals.Charge, charge);
        Dirty(trap);
    }

    private void OnExamined(Entity<MCXenoResinTrapComponent> trap, ref ExaminedEvent args)
    {
        if (!_hive.FromSameHive(trap.Owner, args.Examiner))
            return;

        args.PushText(Loc.GetString(trap.Comp.Charge switch
        {
            MCXenoResinTrapCharge.Empty => "mc-xeno-resin-trap-empty",
            MCXenoResinTrapCharge.Hugger => "mc-xeno-resin-trap-hugger",
            MCXenoResinTrapCharge.AcidGas or MCXenoResinTrapCharge.NeuroGas => "mc-xeno-resin-trap-gas",
            _ => "mc-xeno-resin-trap-acid",
        }));
    }
}
