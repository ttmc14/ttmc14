using Content.Shared._MC.Armor.Modules.Core.Components;
using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.HealthExaminable;
using Content.Shared.Inventory;
using Robust.Shared.Containers;
using Robust.Shared.Network;

namespace Content.Shared._MC.Armor.Modules.Features.Pluto;

public sealed class MCModulePlutoSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly InventorySystem _inventory = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCModulePlutoComponent, MCArmorModuleUserChangedEvent>(OnWearerChanged);
        SubscribeLocalEvent<MCModulePlutoComponent, EntGotInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<MCModulePlutoComponent, EntGotRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<MCModulePlutoComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<MCPlutoConcealedComponent, HealthExamineAttemptEvent>(OnHealthExamine);
    }

    private void OnWearerChanged(Entity<MCModulePlutoComponent> ent, ref MCArmorModuleUserChangedEvent args)
    {
        if (_net.IsClient)
            return;

        SetWearer(ent, args.NewUser);
    }

    private void OnInserted(Entity<MCModulePlutoComponent> ent, ref EntGotInsertedIntoContainerMessage args)
    {
        if (_net.IsClient || !TryComp<MCArmorModularClothingComponent>(args.Container.Owner, out var armor) ||
            armor.ContainerId != args.Container.ID)
            return;

        SetWearer(ent, armor.CurrentUser);
    }

    private void OnRemoved(Entity<MCModulePlutoComponent> ent, ref EntGotRemovedFromContainerMessage args)
    {
        if (_net.IsServer)
        {
            SetWearer(ent, null);
        }
    }

    private void OnShutdown(Entity<MCModulePlutoComponent> ent, ref ComponentShutdown args)
    {
        if (_net.IsServer)
        {
            SetWearer(ent, null);
        }
    }

    private void SetWearer(Entity<MCModulePlutoComponent> ent, EntityUid? wearer)
    {
        if (wearer is not null && !_inventory.InSlotWithFlags(Transform(ent).ParentUid, SlotFlags.OUTERCLOTHING))
        {
            wearer = null;
        }

        if (ent.Comp.Wearer == wearer)
            return;

        if (ent.Comp.Wearer is { } old && TryComp<MCPlutoConcealedComponent>(old, out var concealed))
        {
            concealed.Modules.Remove(ent.Owner);
            if (concealed.Modules.Count == 0 && !TerminatingOrDeleted(old))
            {
                RemComp<MCPlutoConcealedComponent>(old);
            }
        }

        ent.Comp.Wearer = wearer;
        if (wearer is { } current)
        {
            EnsureComp<MCPlutoConcealedComponent>(current).Modules.Add(ent.Owner);
        }
    }

    private void OnHealthExamine(Entity<MCPlutoConcealedComponent> ent, ref HealthExamineAttemptEvent args)
    {
        if (HasComp<XenoComponent>(args.Observer))
        {
            args.Cancelled = true;
        }
    }
}
