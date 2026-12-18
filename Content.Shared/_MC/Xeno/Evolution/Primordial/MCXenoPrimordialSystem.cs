using Content.Shared._MC.Xeno.Hive.Events;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared.Actions;
using Robust.Shared.Network;

namespace Content.Shared._MC.Xeno.Evolution.Primordial;

public sealed class MCXenoPrimordialSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoPrimordialComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<MCXenoPrimordialComponent, MCXenoHiveChangedEvent>(OnHiveChanged);
        SubscribeLocalEvent<MCXenoPrimordialComponent, ComponentShutdown>(OnShutdown);
    }

    /// <summary>
    /// Returns whether the hive has already purchased the specified rank.
    /// </summary>
    public bool IsUnlocked(EntityUid hive, int tier)
    {
        return TryComp<MCXenoHivePrimordialComponent>(hive, out var primordial) && primordial.Unlocked.Contains(tier);
    }

    /// <summary>
    /// Grants a tier to the hive and updates the matching strains already present in it.
    /// </summary>
    public bool TryUnlock(EntityUid hive, int tier)
    {
        if (_net.IsClient || tier is < 1 or > 4)
            return false;

        var primordial = EnsureComp<MCXenoHivePrimordialComponent>(hive);
        if (!primordial.Unlocked.Add(tier))
            return false;

        Dirty(hive, primordial);
        var query = EntityQueryEnumerator<MCXenoPrimordialComponent>();
        while (query.MoveNext(out var uid, out var xeno))
        {
            if (xeno.Tier == tier && _hive.IsMember(uid, hive))
                Refresh((uid, xeno));
        }

        return true;
    }

    private void OnMapInit(Entity<MCXenoPrimordialComponent> xeno, ref MapInitEvent args)
    {
        if (_net.IsServer)
            Refresh(xeno);
    }

    private void OnHiveChanged(Entity<MCXenoPrimordialComponent> xeno, ref MCXenoHiveChangedEvent args)
    {
        if (_net.IsServer)
            Refresh(xeno);
    }

    private void OnShutdown(Entity<MCXenoPrimordialComponent> xeno, ref ComponentShutdown args)
    {
        if (_net.IsServer && !TerminatingOrDeleted(xeno))
            Revoke(xeno);
    }

    private void Refresh(Entity<MCXenoPrimordialComponent> xeno)
    {
        if (_hive.GetHive(xeno.Owner) is not { } hive || !IsUnlocked(hive, xeno.Comp.Tier))
        {
            Revoke(xeno);
            return;
        }

        if (xeno.Comp.Granted.Count > 0)
            return;

        foreach (var prototype in xeno.Comp.Actions)
        {
            if (_actions.AddAction(xeno.Owner, prototype) is { } action)
                xeno.Comp.Granted.Add(action);
        }
    }

    private void Revoke(Entity<MCXenoPrimordialComponent> xeno)
    {
        foreach (var action in xeno.Comp.Granted)
        {
            if (!TerminatingOrDeleted(action))
                _actions.RemoveAction(xeno.Owner, action);
        }

        xeno.Comp.Granted.Clear();
    }
}
