using Content.Shared._MC.Roomba;
using Content.Shared._RMC14.Areas;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Item;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._MC.Roomba;

/// <summary>
/// Pairs each console with one vacuum and keeps recovered items available between replacements.
/// </summary>
public sealed partial class MCRoombaSystem : EntitySystem
{
    [Dependency] private AreaSystem _areas = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCRoombaConsoleComponent, MapInitEvent>(OnInit);
        SubscribeLocalEvent<MCRoombaConsoleComponent, EntityTerminatingEvent>(OnConsoleDeleted);
        SubscribeLocalEvent<MCRoombaComponent, EntityTerminatingEvent>(OnRobotDeleted);
        SubscribeLocalEvent<MCRoombaConsoleComponent, EntGotRemovedFromContainerMessage>(OnRemoved);
        Subs.BuiEvents<MCRoombaConsoleComponent>(MCRoombaUi.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnOpened);
            subs.Event<MCRoombaRetrieveMessage>(OnRetrieve);
            subs.Event<MCRoombaAreaMessage>(OnArea);
        });
    }

    private void OnInit(Entity<MCRoombaConsoleComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.Bin = _containers.EnsureContainer<Container>(ent, "roomba-bin");
    }

    private void OnConsoleDeleted(Entity<MCRoombaConsoleComponent> ent, ref EntityTerminatingEvent args)
    {
        QueueDel(ent.Comp.Active);
    }

    private void OnRobotDeleted(Entity<MCRoombaComponent> ent, ref EntityTerminatingEvent args)
    {
        if (ent.Comp.Console is not { } uid || TerminatingOrDeleted(uid) ||
            !TryComp<MCRoombaConsoleComponent>(uid, out var console) || console.Active != ent.Owner)
            return;

        console.Active = null;
        console.ReplaceAt = _timing.CurTime + TimeSpan.FromMinutes(1);
        Refresh((uid, console));
    }

    private void OnOpened(Entity<MCRoombaConsoleComponent> ent, ref BoundUIOpenedEvent args)
    {
        Refresh(ent);
    }

    private void OnRemoved(Entity<MCRoombaConsoleComponent> ent, ref EntGotRemovedFromContainerMessage args)
    {
        if (args.Container == ent.Comp.Bin && !TerminatingOrDeleted(ent))
        {
            Refresh(ent);
        }
    }

    private void OnRetrieve(Entity<MCRoombaConsoleComponent> ent, ref MCRoombaRetrieveMessage args)
    {
        if (!TryGetEntity(args.Item, out var item) || !ent.Comp.Bin.Contains(item.Value) ||
            !_containers.Remove(item.Value, ent.Comp.Bin))
            return;

        _hands.PickupOrDrop(args.Actor, item.Value, dropNear: true);
    }

    private void OnArea(Entity<MCRoombaConsoleComponent> ent, ref MCRoombaAreaMessage args)
    {
        if (args.Area is null || !GetAreas(ent).ContainsKey(args.Area))
            return;

        if (args.Area.Length == 0)
        {
            ent.Comp.ExcludeUnmarked = !args.Enabled;
            ApplyAreas(ent);
            return;
        }

        if (args.Enabled)
        {
            ent.Comp.Excluded.Remove(args.Area);
            ApplyAreas(ent);
            return;
        }

        ent.Comp.Excluded.Add(args.Area);

        ApplyAreas(ent);
    }

    private Dictionary<string, bool> GetAreas(Entity<MCRoombaConsoleComponent> ent)
    {
        var result = new Dictionary<string, bool> { [string.Empty] = !ent.Comp.ExcludeUnmarked };
        if (TryComp<AreaGridComponent>(Transform(ent).GridUid, out var grid))
        {
            foreach (var area in _areas.GetMappedAreas(grid))
            {
                result[area.Id] = !ent.Comp.Excluded.Contains(area.Id);
            }
        }

        return result;
    }

    private void Refresh(Entity<MCRoombaConsoleComponent> ent)
    {
        if (!_ui.IsUiOpen(ent.Owner, MCRoombaUi.Key))
            return;

        var items = new Dictionary<NetEntity, string>();
        foreach (var item in ent.Comp.Bin.ContainedEntities)
        {
            items.Add(GetNetEntity(item), Name(item));
        }

        _ui.SetUiState(ent.Owner, MCRoombaUi.Key, new MCRoombaState(items, GetAreas(ent), ent.Comp.Active != null));
    }

    private void CollectTile(Entity<MCRoombaConsoleComponent> ent, EntityCoordinates center, EntityUid agent)
    {
        const LookupFlags flags = LookupFlags.Dynamic | LookupFlags.Sundries;
        var changed = false;
        foreach (var (item, _) in _lookup.GetEntitiesInRange<ItemComponent>(center, 0.72f, flags))
        {
            var xform = Transform(item);
            if (xform.ParentUid != center.EntityId || xform.Anchored ||
                xform.LocalPosition.Floored() != center.Position.Floored() || _containers.IsEntityInContainer(item))
                continue;

            var start = xform.Coordinates;
            var rotation = xform.LocalRotation;
            if (!_containers.Insert(item, ent.Comp.Bin))
                continue;

            changed = true;
            var ev = new MCRoombaPickupEvent(GetNetEntity(item), GetNetCoordinates(start),
                Transform(agent).LocalPosition, rotation);
            RaiseNetworkEvent(ev, Filter.Pvs(agent));
        }

        if (changed)
        {
            Refresh(ent);
        }
    }

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<MCRoombaConsoleComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var console, out var xform))
        {
            if (!xform.Anchored || xform.GridUid is not { } home || !TryComp<MapGridComponent>(home, out var grid))
                continue;

            if (console.Active is { } agent)
            {
                Collect((uid, console), agent, (home, grid));
                continue;
            }

            if (_timing.CurTime < console.ReplaceAt)
                continue;

            console.ReplaceAt = _timing.CurTime + TimeSpan.FromSeconds(2);
            var origin = _maps.CoordinatesToTile(home, grid, xform.Coordinates);
            if (!_navigation.TryFindDeployment((home, grid), origin, out var position))
                continue;

            var spawned = SpawnAttachedTo(console.Robot, position);
            Comp<MCRoombaComponent>(spawned).Console = uid;
            console.Active = spawned;
            ApplyAreas((uid, console));
        }
    }
}
