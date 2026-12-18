using Content.Shared._MC.Xeno.Heal;
using Content.Shared._MC.Xeno.Hive.Join;
using Content.Shared._MC.Xeno.Hive.Status.UI;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared.Coordinates;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.Royal;

public sealed class MCXenoRoyalCommandSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly MCXenoHealSystem _heal = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;
    [Dependency] private readonly SharedEyeSystem _eyes = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly SharedUserInterfaceSystem _ui = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoRoyalCommandComponent, MCXenoRoyalOverwatchActionEvent>(OnOverwatch);
        SubscribeLocalEvent<MCXenoRoyalCommandComponent, MCXenoRoyalCallActionEvent>(OnCall);
        SubscribeLocalEvent<MCXenoRoyalCommandComponent, MCXenoRoyalRallyActionEvent>(OnRally);
        SubscribeLocalEvent<MCXenoRoyalCommandComponent, ComponentShutdown>(OnShutdown);
    }

    /// <summary>
    /// Moves the ruler's view to a living member of the same hive on this map.
    /// </summary>
    public void Watch(Entity<MCXenoRoyalCommandComponent> ruler, EntityUid target)
    {
        if (_net.IsClient || !TryComp<EyeComponent>(ruler, out var eye))
            return;

        if (target == ruler.Owner || target == ruler.Comp.WatchTarget)
        {
            StopWatching(ruler);
            return;
        }

        if (!CanWatch(ruler, target))
            return;

        if (ruler.Comp.WatchTarget is null)
            ruler.Comp.PreviousEyeTarget = eye.Target;

        ruler.Comp.WatchTarget = target;
        ruler.Comp.WatchOrigin = _transform.GetMapCoordinates(ruler);
        _eyes.SetTarget(ruler, target, eye);
        _ui.CloseUi(ruler.Owner, MCXenoHiveStatusUI.Key, ruler.Owner);
    }

    private void OnOverwatch(Entity<MCXenoRoyalCommandComponent> ruler, ref MCXenoRoyalOverwatchActionEvent args)
    {
        if (_net.IsClient || args.Handled || !_mobs.IsAlive(ruler))
            return;

        args.Handled = true;
        if (ruler.Comp.WatchTarget is not null)
        {
            StopWatching(ruler);
            return;
        }

        _ui.TryOpenUi(ruler.Owner, MCXenoHiveStatusUI.Key, ruler.Owner);
    }

    private bool CanWatch(EntityUid ruler, EntityUid target)
    {
        return _mobs.IsAlive(ruler) && !TerminatingOrDeleted(target) && HasComp<MobStateComponent>(target) &&
               !_mobs.IsDead(target) && _hive.FromSameHive(ruler, target) &&
               Transform(ruler).MapID == Transform(target).MapID;
    }

    private void StopWatching(Entity<MCXenoRoyalCommandComponent> ruler)
    {
        if (ruler.Comp.WatchTarget is not { } target)
            return;

        if (TryComp<EyeComponent>(ruler, out var eye) && eye.Target == target)
        {
            var previous = ruler.Comp.PreviousEyeTarget;
            _eyes.SetTarget(ruler, previous is { } uid && !TerminatingOrDeleted(uid) ? uid : null, eye);
        }

        ruler.Comp.WatchTarget = null;
        ruler.Comp.PreviousEyeTarget = null;
    }

    private void OnShutdown(Entity<MCXenoRoyalCommandComponent> ruler, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ruler))
            StopWatching(ruler);
    }

    private void OnCall(Entity<MCXenoRoyalCommandComponent> ruler, ref MCXenoRoyalCallActionEvent args)
    {
        if (_net.IsClient || args.Handled || !_mobs.IsAlive(ruler) || _hive.GetHive(ruler.Owner) is not { } hive)
            return;

        if (hive.Comp.BurrowedLarva <= 0)
        {
            _popup.PopupEntity(Loc.GetString("mc-xeno-royal-call-empty"), ruler, ruler);
            return;
        }

        if (!_plasma.HasPlasma(ruler, 400))
        {
            _popup.PopupEntity(Loc.GetString("mc-xeno-primordial-shot-no-plasma"), ruler, ruler);
            return;
        }

        args.Handled = true;
        _plasma.RemovePlasma(ruler, 400);
        ruler.Comp.CallHive = hive.Owner;
        ruler.Comp.CallUntil = _timing.CurTime + TimeSpan.FromSeconds(15);
        var offer = new MCBurrowedLarvaSpawnPointAvailableEvent(hive);
        RaiseLocalEvent(ref offer);
        _popup.PopupEntity(Loc.GetString("mc-xeno-royal-call-active"), ruler, ruler);
    }

    /// <summary>
    /// Finds a living ruler in the hive who is currently calling burrowed larvae.
    /// </summary>
    /// <returns>The ruler's spawn point and the end of its call window, if available.</returns>
    public (EntityCoordinates Coordinates, TimeSpan Expires)? GetLarvaSpawnPoint(EntityUid hive)
    {
        var latest = _timing.CurTime;
        EntityUid? host = null;
        var query = EntityQueryEnumerator<MCXenoRoyalCommandComponent>();
        while (query.MoveNext(out var uid, out var command))
        {
            if (command.CallHive != hive || command.CallUntil <= latest || !_mobs.IsAlive(uid) ||
                !_hive.IsMember(uid, hive))
            {
                continue;
            }

            host = uid;
            latest = command.CallUntil;
        }

        return host is { } ruler ? (ruler.ToCoordinates(), latest) : null;
    }

    private void OnRally(Entity<MCXenoRoyalCommandComponent> ruler, ref MCXenoRoyalRallyActionEvent args)
    {
        if (_net.IsClient || args.Handled || !_mobs.IsAlive(ruler) || !_hive.HasHive(ruler.Owner))
            return;

        args.Handled = true;
        var coordinates = _transform.GetMoverCoordinates(ruler);
        var maximum = _heal.GetHealthAlive(ruler);
        var health = maximum > 0 ? Math.Clamp(_heal.GetHealth(ruler) / maximum, 0f, 1f) : 0f;
        var message = Loc.GetString("mc-xeno-royal-rally-message",
            ("ruler", Name(ruler)), ("location", Name(coordinates.EntityId)),
            ("x", (int) MathF.Floor(coordinates.X)), ("y", (int) MathF.Floor(coordinates.Y)),
            ("health", (int) MathF.Round(health * 100f)));

        var query = EntityQueryEnumerator<MobStateComponent, ActorComponent>();
        while (query.MoveNext(out var uid, out _, out _))
        {
            if (!_mobs.IsDead(uid) && _hive.FromSameHive(ruler.Owner, uid))
                _popup.PopupEntity(message, uid, uid, PopupType.Medium);
        }
    }

    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<MCXenoRoyalCommandComponent>();
        while (query.MoveNext(out var uid, out var command))
        {
            if (command.WatchTarget is not { } target)
                continue;

            if (!CanWatch(uid, target) || _transform.GetMapCoordinates(uid) != command.WatchOrigin)
                StopWatching((uid, command));
        }
    }
}
