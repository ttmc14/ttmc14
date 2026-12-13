using Content.Shared._MC.Engineering.Deploy.Components;
using Content.Shared._MC.Engineering.Deploy.Events;
using Content.Shared._RMC14.Evasion;
using Content.Shared._RMC14.Marines;
using Content.Shared._RMC14.Marines.Orders;
using Content.Shared.Hands;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Timing;
using Robust.Shared.Maths;

namespace Content.Shared._MC.Flag;

public sealed class MCFlagOrderSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = default!;
    [Dependency] private readonly EvasionSystem _evasion = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    private readonly HashSet<Entity<MarineComponent>> _receivers = new();
    private readonly HashSet<EntityUid> _heldFlags = new();
    private readonly Dictionary<EntityUid, TimeSpan> _nextUpdate = new();

    public override void Initialize()
    {
        SubscribeLocalEvent<MCFlagOrderComponent, MCDeployChangedStateEvent>(OnDeployChanged);
        SubscribeLocalEvent<MCFlagOrderComponent, GotEquippedHandEvent>(OnEquippedHand);
        SubscribeLocalEvent<MCFlagOrderComponent, GotUnequippedHandEvent>(OnUnequippedHand);
        SubscribeLocalEvent<MCFlagOrderComponent, ComponentRemove>(OnRemoved);
    }

    public override void Update(float frameTime)
    {
        var time = _timing.CurTime;

        var deployedQuery = AllEntityQuery<MCFlagOrderComponent, MCDeployComponent, TransformComponent>();
        while (deployedQuery.MoveNext(out var uid, out var flag, out var deploy, out var xform))
        {
            if (deploy.State != MCDeployState.Deployed)
                continue;

            if (!_nextUpdate.TryGetValue(uid, out var next) || time >= next)
            {
                _nextUpdate[uid] = time + flag.RepeatInterval;
                IssueArea(uid, flag, xform, flag.DeployedRadius, flag.DeployedMultiplier, flag.DeployedDuration);
            }
        }

        foreach (var flagUid in _heldFlags)
        {
            if (!TryComp<MCFlagOrderComponent>(flagUid, out var flag) || Deleted(flagUid))
                continue;

            if (!_nextUpdate.TryGetValue(flagUid, out var next) || time >= next)
            {
                _nextUpdate[flagUid] = time + flag.RepeatInterval;

                if (!_container.TryGetContainingContainer((flagUid, null, null), out var container) ||
                    !TryComp<TransformComponent>(container.Owner, out var holderXform))
                    continue;

                IssueArea(flagUid, flag, holderXform, flag.HeldRadius, flag.HeldMultiplier, flag.HeldDuration);
            }
        }
    }

    #region События

    private void OnDeployChanged(Entity<MCFlagOrderComponent> ent, ref MCDeployChangedStateEvent args)
    {
        if (_timing.ApplyingState)
            return;

        if (args.State == MCDeployState.Deployed)
        {
            // Перебиваем угол, который поставил MCDeploySystem (он ориентирует на направление взгляда игрока)
            _transform.SetLocalRotation(ent, ent.Comp.DeployedRotation);

            _nextUpdate[ent] = _timing.CurTime + ent.Comp.RepeatInterval;
            IssueArea(ent, ent.Comp, Transform(ent), ent.Comp.DeployedRadius, ent.Comp.DeployedMultiplier, ent.Comp.DeployedDuration);
        }
        else
        {
            _nextUpdate.Remove(ent);
        }
    }

    private void OnEquippedHand(Entity<MCFlagOrderComponent> ent, ref GotEquippedHandEvent args)
    {
        if (_timing.ApplyingState)
            return;

        _heldFlags.Add(ent);
        _nextUpdate[ent] = _timing.CurTime + ent.Comp.RepeatInterval;

        // Первый залп сразу при взятии в руки
        if (_container.TryGetContainingContainer((ent, null, null), out var container) &&
            TryComp<TransformComponent>(container.Owner, out var holderXform))
        {
            IssueArea(ent, ent.Comp, holderXform, ent.Comp.HeldRadius, ent.Comp.HeldMultiplier, ent.Comp.HeldDuration);
        }
    }

    private void OnUnequippedHand(Entity<MCFlagOrderComponent> ent, ref GotUnequippedHandEvent args)
    {
        if (_timing.ApplyingState)
            return;

        _heldFlags.Remove(ent);
        _nextUpdate.Remove(ent);
    }

    private void OnRemoved(Entity<MCFlagOrderComponent> ent, ref ComponentRemove args)
    {
        _heldFlags.Remove(ent);
        _nextUpdate.Remove(ent);
    }

    #endregion

    #region Выдача приказов

    private void IssueArea(EntityUid flag, MCFlagOrderComponent comp, TransformComponent xform, float radius, int multiplier, TimeSpan duration)
    {
        _receivers.Clear();
        _lookup.GetEntitiesInRange(xform.Coordinates, radius, _receivers);

        foreach (var receiver in _receivers)
        {
            if (_mobState.IsDead(receiver))
                continue;

            IssueTo(receiver, comp, multiplier, duration);
        }
    }

    private void IssueTo(EntityUid marine, MCFlagOrderComponent comp, int multiplier, TimeSpan duration)
    {
        if (comp.GiveFocus)
            AddOrder<FocusOrderComponent>(marine, multiplier, duration);

        if (comp.GiveMove)
            AddOrder<MoveOrderComponent>(marine, multiplier, duration);

        if (comp.GiveHold)
            AddOrder<HoldOrderComponent>(marine, multiplier, duration);
    }

    private void AddOrder<T>(EntityUid uid, int multiplier, TimeSpan duration)
        where T : IOrderComponent, new()
    {
        if (!HasComp<MarineComponent>(uid))
            return;

        var comp = EnsureComp<T>(uid);
        comp.Received.Add((multiplier, _timing.CurTime + duration));
        comp.Received.Sort((a, b) => a.CompareTo(b));

        _movement.RefreshMovementSpeedModifiers(uid);
        _evasion.RefreshEvasionModifiers(uid);
    }

    #endregion
}
