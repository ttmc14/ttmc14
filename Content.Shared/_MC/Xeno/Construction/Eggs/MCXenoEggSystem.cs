using Content.Shared._MC.Xeno.Constructions.ResinTrap;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.StepTrigger.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Construction.Eggs;

public sealed class MCXenoEggSystem : EntitySystem
{
    private static readonly EntProtoId Egg = "MCXenoRoyalEgg";
    private static readonly EntProtoId Hugger = "MCXenoFaceHugger";
    private static readonly TimeSpan GrowthTime = TimeSpan.FromSeconds(30);
    private const string HuggerSlot = "hugger";
    private const int Cost = 200;

    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly MCXenoConstructionSystem _construction = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = null!;
    [Dependency] private readonly SharedContainerSystem _containers = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly SharedHandsSystem _hands = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoRoyalEggLayerComponent, MCXenoRoyalEggActionEvent>(OnLayEgg);
        SubscribeLocalEvent<MCXenoRoyalEggLayerComponent, MCXenoRoyalEggDoAfterEvent>(OnEggLaid);
        SubscribeLocalEvent<MCXenoEggComponent, MapInitEvent>(OnEggMapInit);
        SubscribeLocalEvent<MCXenoEggComponent, StepTriggeredOnEvent>(OnStep);
        SubscribeLocalEvent<MCXenoEggComponent, InteractHandEvent>(OnHand);
        SubscribeLocalEvent<MCXenoEggComponent, InteractUsingEvent>(OnRefill);
    }

    private void OnLayEgg(Entity<MCXenoRoyalEggLayerComponent> queen, ref MCXenoRoyalEggActionEvent args)
    {
        if (_net.IsClient || args.Handled || !CanLay(queen))
            return;

        var finish = new MCXenoRoyalEggDoAfterEvent(GetNetEntity(args.Action));
        var doAfter = new DoAfterArgs(EntityManager, queen, TimeSpan.FromSeconds(2.5), finish, queen)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            RequireCanInteract = true,
        };
        args.Handled = _doAfter.TryStartDoAfter(doAfter);
    }

    private bool CanLay(EntityUid queen)
    {
        if (!_plasma.HasPlasma(queen, Cost))
        {
            _popup.PopupEntity(Loc.GetString("mc-xeno-primordial-shot-no-plasma"), queen, queen);
            return false;
        }

        if (_construction.CanPlace(queen, Transform(queen).Coordinates, out var error))
            return true;

        _popup.PopupEntity(Loc.GetString(error), queen, queen);
        return false;
    }

    private void OnEggLaid(Entity<MCXenoRoyalEggLayerComponent> queen, ref MCXenoRoyalEggDoAfterEvent args)
    {
        if (_net.IsClient || args.Handled || args.Cancelled ||
            _actions.GetAction(GetEntity(args.Action), false) is not { } action ||
            action.Comp.AttachedEntity != queen.Owner || !CanLay(queen))
        {
            return;
        }

        args.Handled = true;
        _plasma.RemovePlasma(queen.Owner, Cost);
        _actions.SetCooldown(action.Owner, TimeSpan.FromSeconds(12));
        var egg = Spawn(Egg, Transform(queen).Coordinates);
        _hive.SetSameHive(queen.Owner, egg);
    }

    private void OnEggMapInit(Entity<MCXenoEggComponent> egg, ref MapInitEvent args)
    {
        if (_net.IsServer)
            egg.Comp.ReadyAt = _timing.CurTime + GrowthTime;
    }

    private void OnStep(Entity<MCXenoEggComponent> egg, ref StepTriggeredOnEvent args)
    {
        if (_net.IsServer && egg.Comp.Stage == MCXenoEggStage.Ready &&
            HasComp<HumanoidAppearanceComponent>(args.Tripper) && !_mobs.IsDead(args.Tripper) &&
            !_hive.FromSameHive(egg.Owner, args.Tripper))
        {
            Hatch(egg);
        }
    }

    private void OnHand(Entity<MCXenoEggComponent> egg, ref InteractHandEvent args)
    {
        if (_net.IsClient || args.Handled || egg.Comp.Stage != MCXenoEggStage.Ready ||
            !_hive.FromSameHive(egg.Owner, args.User))
        {
            return;
        }

        args.Handled = true;
        _hands.TryPickupAnyHand(args.User, Hatch(egg));
    }

    private void OnRefill(Entity<MCXenoEggComponent> egg, ref InteractUsingEvent args)
    {
        if (_net.IsClient || args.Handled || egg.Comp.Stage != MCXenoEggStage.Empty ||
            !HasComp<MCXenoResinTrapPassengerComponent>(args.Used) || _mobs.IsDead(args.Used) ||
            !_hive.FromSameHive(egg.Owner, args.User) || !_hive.FromSameHive(egg.Owner, args.Used))
        {
            return;
        }

        var slot = _containers.EnsureContainer<ContainerSlot>(egg.Owner, HuggerSlot);
        if (!_hands.TryDropIntoContainer(args.User, args.Used, slot))
            return;

        SetStage(egg, MCXenoEggStage.Ready);
        args.Handled = true;
    }

    private EntityUid Hatch(Entity<MCXenoEggComponent> egg)
    {
        SetStage(egg, MCXenoEggStage.Empty);
        if (_containers.TryGetContainer(egg.Owner, HuggerSlot, out var slot) &&
            slot is ContainerSlot { ContainedEntity: { } stored } && _containers.Remove(stored, slot, force: true))
        {
            return stored;
        }

        var hugger = Spawn(Hugger, Transform(egg).Coordinates);
        _hive.SetSameHive(egg.Owner, hugger);
        return hugger;
    }

    private void SetStage(Entity<MCXenoEggComponent> egg, MCXenoEggStage stage)
    {
        egg.Comp.Stage = stage;
        _appearance.SetData(egg.Owner, MCXenoEggVisuals.Stage, stage);
    }

    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<MCXenoEggComponent>();
        while (query.MoveNext(out var uid, out var egg))
        {
            if (egg.Stage == MCXenoEggStage.Growing && _timing.CurTime >= egg.ReadyAt)
                SetStage((uid, egg), MCXenoEggStage.Ready);
        }
    }
}
