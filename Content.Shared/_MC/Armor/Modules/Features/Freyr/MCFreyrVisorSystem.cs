using Content.Shared._MC.Armor.Modules.Core.Components;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Robust.Shared.Network;

namespace Content.Shared._MC.Armor.Modules.Features.Freyr;

public sealed class MCFreyrVisorSystem : EntitySystem
{
    [Dependency] private readonly BlurryVisionSystem _blur = null!;
    [Dependency] private readonly InventorySystem _inventory = null!;
    [Dependency] private readonly INetManager _net = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        SubscribeLocalEvent<MCFreyrVisorComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<MCFreyrVisorComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<MCFreyrVisorComponent, GotEquippedEvent>(OnEquip);
        SubscribeLocalEvent<MCFreyrVisorComponent, GotUnequippedEvent>(OnUnequip);
        SubscribeLocalEvent<MCFreyrVisorComponent, InventoryRelayedEvent<GetBlurEvent>>(OnGetBlur);
    }

    /// <summary>
    /// Returns whether the wearer has a Freyr visor in the head slot.
    /// </summary>
    public bool IsProtected(EntityUid wearer)
    {
        return _inventory.TryGetSlotEntity(wearer, "head", out var helmet) &&
            HasComp<MCFreyrVisorComponent>(helmet);
    }

    private void OnStartup(Entity<MCFreyrVisorComponent> ent, ref ComponentStartup args)
    {
        RefreshHelmet(ent);
    }

    private void OnShutdown(Entity<MCFreyrVisorComponent> ent, ref ComponentShutdown args)
    {
        RefreshHelmet(ent);
    }

    private void RefreshHelmet(EntityUid helmet)
    {
        if (_net.IsClient || !TryComp<MCArmorModularClothingComponent>(helmet, out var armor) ||
            armor.CurrentUser is not { } wearer || TerminatingOrDeleted(wearer))
            return;

        _blur.UpdateBlurMagnitude(wearer);
    }

    private void OnEquip(Entity<MCFreyrVisorComponent> ent, ref GotEquippedEvent args)
    {
        if (_net.IsClient || (args.SlotFlags & SlotFlags.HEAD) == 0)
            return;

        _blur.UpdateBlurMagnitude(args.Equipee);
    }

    private void OnUnequip(Entity<MCFreyrVisorComponent> ent, ref GotUnequippedEvent args)
    {
        if (_net.IsClient || (args.SlotFlags & SlotFlags.HEAD) == 0 || TerminatingOrDeleted(args.Equipee))
            return;

        _blur.UpdateBlurMagnitude(args.Equipee);
    }

    private static void OnGetBlur(
        Entity<MCFreyrVisorComponent> ent,
        ref InventoryRelayedEvent<GetBlurEvent> args)
    {
        if (ent.Comp.LifeStage < ComponentLifeStage.Stopping)
            args.Args.Blur -= args.Args.BaseBlur;
    }
}
