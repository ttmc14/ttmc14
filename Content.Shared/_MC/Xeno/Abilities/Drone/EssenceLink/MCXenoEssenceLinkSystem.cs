using Content.Shared._MC.Damage;
using Content.Shared._MC.Xeno.Heal;
using Content.Shared._MC.Xeno.Hive.Events;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._MC.Xeno.Sunder;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.DoAfter;
using Content.Shared.Mobs;
using Content.Shared.Popups;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.Drone.EssenceLink;

/// <summary>
/// Establishes one reversible healing link, maintains its level and shares active healing between partners.
/// </summary>
public sealed partial class MCXenoEssenceLinkSystem : MCXenoAbilitySystem
{
    private static readonly EntProtoId SharedHealEffect = "RMCEffectHeal";

    [Dependency] private IGameTiming _timing = null!;
    [Dependency] private SharedDoAfterSystem _doAfter = null!;
    [Dependency] private SharedTransformSystem _transform = null!;
    [Dependency] private SharedMapSystem _map = null!;
    [Dependency] private SharedPopupSystem _popup = null!;
    [Dependency] private MCXenoHealSystem _heal = null!;
    [Dependency] private MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private MCXenoSunderSystem _sunder = null!;
    [Dependency] private MCDamageableSystem _damage = null!;

    /// <summary>
    /// Checks whether the drone and target still share an established link.
    /// </summary>
    /// <returns>Whether both endpoints are alive and refer to the same link.</returns>
    public bool IsLinked(EntityUid drone, EntityUid target) =>
        TryComp<MCXenoEssenceLinkComponent>(drone, out var link) && link.Target == target &&
        TryComp<MCXenoEssenceLinkTargetComponent>(target, out var recipient) && recipient.Drone == drone &&
        !IsDead(drone) && IsLivingHiveMember(drone, target);

    /// <summary>
    /// Gets the other endpoint while the link is active and has at least one level.
    /// </summary>
    /// <returns>The partner, if the link can share its effects.</returns>
    public EntityUid? GetActivePartner(EntityUid endpoint)
    {
        if (TryComp<MCXenoEssenceLinkComponent>(endpoint, out var link) &&
            link.Target is { } target &&
            link is { InRange: true, Level: > 0 } &&
            IsLinked(endpoint, target))
            return target;

        if (TryComp<MCXenoEssenceLinkTargetComponent>(endpoint, out var recipient) &&
            TryComp(recipient.Drone, out link) &&
            link is { InRange: true, Level: > 0 } &&
            IsLinked(recipient.Drone, endpoint))
            return recipient.Drone;

        return null;
    }

    /// <summary>
    /// Checks tile distance on one map, counting diagonal steps as one tile.
    /// </summary>
    /// <returns>Whether the endpoints are within the inclusive tile range.</returns>
    public bool IsWithinTileRange(EntityUid origin, EntityUid target, int range)
    {
        var start = Transform(origin);
        var end = Transform(target);

        if (start.MapID == MapId.Nullspace || start.MapID != end.MapID)
            return false;

        var offset = start.GridUid is { } gridUid && gridUid == end.GridUid &&
                     TryComp<MapGridComponent>(gridUid, out var grid)
            ? _map.TileIndicesFor(gridUid, grid, start.Coordinates) -
              _map.TileIndicesFor(gridUid, grid, end.Coordinates)
            : _transform.GetWorldPosition(start).Floored() - _transform.GetWorldPosition(end).Floored();

        return float.Max(float.Abs(offset.X), float.Abs(offset.Y)) <= range;
    }

    private bool CanLink(Entity<MCXenoEssenceLinkComponent> drone, EntityUid target) =>
        drone.Owner != target && drone.Comp.Target is null && !IsDead(drone) &&
        TryComp<XenoComponent>(target, out var xeno) && xeno.Tier > 0 &&
        IsLivingHiveMember(drone, target) && IsWithinTileRange(drone, target, drone.Comp.StartRange) &&
        !HasComp<MCXenoEssenceLinkTargetComponent>(drone) && !HasComp<MCXenoEssenceLinkTargetComponent>(target) &&
        CompOrNull<MCXenoEssenceLinkComponent>(target)?.Target is null;

    [SubscribeLocalEvent]
    private void OnAction(Entity<MCXenoEssenceLinkComponent> drone, ref MCXenoEssenceLinkActionEvent args)
    {
        if (Net.IsClient || args.Handled || !CanUseAction(drone, args.Action))
            return;

        if (drone.Comp.Target is { } partner)
        {
            if (args.Target != drone.Owner && args.Target != partner)
                return;

            Unlink(drone);
            args.Handled = true;
            return;
        }

        if (_doAfter.GetRunningDoAfter(drone) is not null)
            return;

        if (!CanLink(drone, args.Target))
        {
            _popup.PopupEntity(Loc.GetString("mc-xeno-essence-invalid"), drone, drone);
            return;
        }

        var ev = new MCXenoEssenceLinkDoAfterEvent(args.Action, EntityManager);
        var channel = new DoAfterArgs(EntityManager, drone, drone.Comp.Windup, ev, drone, args.Target)
        {
            BreakOnMove = true,
            RangeCheck = false,
            RequireCanInteract = false,
        };

        args.Handled = _doAfter.TryStartDoAfter(channel);
    }

    [SubscribeLocalEvent]
    private void OnComplete(Entity<MCXenoEssenceLinkComponent> drone, ref MCXenoEssenceLinkDoAfterEvent args)
    {
        if (Net.IsClient ||
            args.Cancelled ||
            args.Handled ||
            args.Target is not { } target ||
            !CanLink(drone, target) ||
            !TryUseAction(drone, args.GetAction(EntityManager)))
            return;

        args.Handled = true;
        var recipient = EnsureComp<MCXenoEssenceLinkTargetComponent>(target);
        recipient.Drone = drone;
        Dirty(target, recipient);

        drone.Comp.Target = target;
        drone.Comp.InRange = true;
        drone.Comp.NextPulse = _timing.CurTime + drone.Comp.PulseInterval;
        drone.Comp.NextWarning = TimeSpan.Zero;
        SetLevel(drone, 1);

        Notify(drone, target, "mc-xeno-essence-start");
    }

    private void SetLevel(Entity<MCXenoEssenceLinkComponent> drone, int level)
    {
        drone.Comp.Level = level;
        drone.Comp.NextLevel = _timing.CurTime + drone.Comp.LevelInterval;
        Dirty(drone);

        ActionSetState<MCXenoEssenceLinkActionEvent>(drone, $"essence_link_{level}");
    }

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        if (Net.IsClient)
            return;

        var query = EntityQueryEnumerator<MCXenoEssenceLinkComponent>();
        while (query.MoveNext(out var uid, out var link))
        {
            if (link.Target is not { } target || _timing.CurTime < link.NextPulse)
                continue;

            link.NextPulse = _timing.CurTime + link.PulseInterval;

            var inRange = IsWithinTileRange(uid, target, link.Range);
            if (link.InRange != inRange)
            {
                link.InRange = inRange;
                DirtyField(uid, link, nameof(MCXenoEssenceLinkComponent.InRange));

                Notify(uid, target, inRange ? "mc-xeno-essence-resume" : "mc-xeno-essence-pause");
            }

            if (link.Level < MCXenoEssenceLinkComponent.MaxLevel && _timing.CurTime >= link.NextLevel)
                SetLevel((uid, link), link.Level + 1);

            if (inRange)
                Pulse((uid, link), target);
        }
    }

    private void Pulse(Entity<MCXenoEssenceLinkComponent> drone, EntityUid target)
    {
        var link = drone.Comp;
        if (link.Level < 1 || !_damage.HasBruteLoss(target) && !_damage.HasBurnLoss(target))
            return;

        var amount = _heal.GetHealthAlive(target) * link.Regeneration * link.Level;
        var cost = amount * link.PlasmaPerHealth;

        if (!_plasma.HasPlasma(drone, cost))
        {
            if (_timing.CurTime < link.NextWarning)
                return;

            link.NextWarning = _timing.CurTime + TimeSpan.FromSeconds(20);
            Notify(drone, target, "mc-xeno-essence-no-plasma");
            return;
        }

        _heal.HealPassive(target, amount);
        _plasma.RemovePlasma(drone.Owner, cost);
    }

    [SubscribeLocalEvent]
    private void OnDroneHealed(Entity<MCXenoEssenceLinkComponent> drone, ref MCXenoHealedEvent args)
    {
        if (Net.IsClient || drone.Comp.Target is not { } target)
            return;

        Share(drone, target, target, args);
    }

    [SubscribeLocalEvent]
    private void OnTargetHealed(Entity<MCXenoEssenceLinkTargetComponent> target, ref MCXenoHealedEvent args)
    {
        if (Net.IsClient ||
            !TryComp<MCXenoEssenceLinkComponent>(target.Comp.Drone, out var link) ||
            link.Target != target.Owner)
            return;

        Share((target.Comp.Drone, link), target, target.Comp.Drone, args);
    }

    private void Share(
        Entity<MCXenoEssenceLinkComponent> drone,
        EntityUid target,
        EntityUid recipient,
        MCXenoHealedEvent healing)
    {
        if (!drone.Comp.InRange || drone.Comp.Level < 1 || !IsLinked(drone, target))
            return;

        var rate = drone.Comp.SharedHealing * drone.Comp.Level;
        var maxHealth = _heal.GetHealthAlive(recipient);

        var brute = healing.Brute >= 1 ? float.Min(healing.Brute * rate, maxHealth) : 0;
        var burn = healing.Burn >= 1 ? float.Min(healing.Burn * rate, maxHealth) : 0;

        var share = brute + burn;
        if (share <= 0)
            return;

        _heal.HealPassive(recipient, share);
        _sunder.AddSunder(recipient, share * 0.1f);

        ServerSpawnAttachedTo(SharedHealEffect, recipient);
    }

    [SubscribeLocalEvent]
    private void OnDroneHiveChanged(Entity<MCXenoEssenceLinkComponent> drone, ref MCXenoHiveChangedEvent args)
    {
        if (Net.IsClient)
            return;

        Unlink(drone);
    }

    [SubscribeLocalEvent]
    private void OnTargetHiveChanged(Entity<MCXenoEssenceLinkTargetComponent> target, ref MCXenoHiveChangedEvent args)
    {
        if (Net.IsClient)
            return;

        UnlinkTarget(target);
    }

    [SubscribeLocalEvent]
    private void OnDroneState(Entity<MCXenoEssenceLinkComponent> drone, ref MobStateChangedEvent args)
    {
        if (Net.IsClient || args.NewMobState != MobState.Dead)
            return;

        Unlink(drone);
    }

    [SubscribeLocalEvent]
    private void OnTargetState(Entity<MCXenoEssenceLinkTargetComponent> target, ref MobStateChangedEvent args)
    {
        if (Net.IsClient || args.NewMobState != MobState.Dead)
            return;

        UnlinkTarget(target);
    }

    [SubscribeLocalEvent]
    private void OnTargetShutdown(Entity<MCXenoEssenceLinkTargetComponent> target, ref ComponentShutdown args)
    {
        if (Net.IsClient)
            return;

        UnlinkTarget(target, false);
    }

    private void UnlinkTarget(Entity<MCXenoEssenceLinkTargetComponent> target, bool removeRecipient = true)
    {
        if (!TryComp<MCXenoEssenceLinkComponent>(target.Comp.Drone, out var link) ||
            link.Target != target.Owner)
            return;

        Unlink((target.Comp.Drone, link), removeRecipient);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<MCXenoEssenceLinkComponent> drone, ref ComponentShutdown args)
    {
        if (Net.IsClient)
            return;

        Unlink(drone);
    }

    private void Unlink(Entity<MCXenoEssenceLinkComponent> drone, bool removeRecipient = true)
    {
        if (drone.Comp.Target is not { } target)
            return;

        drone.Comp.Target = null;
        drone.Comp.InRange = false;

        if (removeRecipient &&
            TryComp<MCXenoEssenceLinkTargetComponent>(target, out var recipient) &&
            recipient.Drone == drone.Owner)
            RemCompDeferred<MCXenoEssenceLinkTargetComponent>(target);

        if (TerminatingOrDeleted(drone))
            return;

        SetLevel(drone, 0);
        ActionSetCooldown<MCXenoEssenceLinkActionEvent>(drone, drone.Comp.Cooldown);
        Notify(drone, target, "mc-xeno-essence-end");
    }

    private void Notify(EntityUid drone, EntityUid target, LocId key)
    {
        var text = Loc.GetString(key);
        _popup.PopupEntity(text, drone, drone);

        if (!TerminatingOrDeleted(target))
            _popup.PopupEntity(text, target, target);
    }
}
