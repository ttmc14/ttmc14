using Content.Shared._MC.Medical.Defibrillator.Components;
using Content.Shared.Interaction;

namespace Content.Shared._MC.Medical.Defibrillator;

public sealed partial class MCDefibrillatorSystem : EntitySystem
{
    /// <inheritdoc />
    public override void Initialize()
    {
        SubscribeLocalEvent<InteractHandEvent>(OnAnyInteractHand);
        SubscribeLocalEvent<MCDefibrillatorComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<MCDefibrillatorComponent, MCDefibrillatorApplyDoAfterEvent>(OnDoAfter);
        SubscribeLocalEvent<MCDefibrillatorComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnAnyInteractHand(InteractHandEvent args)
    {
        if (_net.IsClient || args.Handled || !_mobState.IsDead(args.Target) ||
            !_inventory.TryGetSlotEntity(args.User, "gloves", out var glovesUid) || glovesUid is not { } gloves)
            return;

        if (!TryComp<MCDefibrillatorComponent>(gloves, out var glovesComp))
            return;

        args.Handled = TryStart((gloves, glovesComp), args.Target, args.User);
    }

    private void OnAfterInteract(Entity<MCDefibrillatorComponent> entity, ref AfterInteractEvent args)
    {
        if (_net.IsClient || args.Handled || args.Target is not { } target)
            return;

        args.Handled = TryStart(entity, target, args.User);
    }

    private void OnDoAfter(Entity<MCDefibrillatorComponent> entity, ref MCDefibrillatorApplyDoAfterEvent args)
    {
        if (_net.IsClient || args.Handled)
            return;

        StopChargingAudio(entity);

        if (args.Cancelled || args.Target is not { } target)
            return;

        args.Handled = true;
        TryApply(entity, target, args.User);
    }

    private void OnShutdown(Entity<MCDefibrillatorComponent> entity, ref ComponentShutdown args)
    {
        if (_net.IsServer)
            StopChargingAudio(entity);
    }
}
