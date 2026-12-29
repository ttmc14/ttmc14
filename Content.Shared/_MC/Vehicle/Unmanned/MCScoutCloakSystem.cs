using Content.Shared._MC.MarkerEye.Events;
using Content.Shared._MC.Stealth;
using Content.Shared._MC.Vehicle.Unmanned.Components;
using Content.Shared._MC.Vehicle.Unmanned.Events;
using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Analyzers;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Vehicle.Unmanned;

/// <summary>
/// Activates the scout cloak after a stationary charge and releases it on disconnect.
/// </summary>
public sealed partial class MCScoutCloakSystem : EntitySystem
{
    [Dependency] private INetManager _net = null!;
    [Dependency] private IGameTiming _timing = null!;
    [Dependency] private SharedDoAfterSystem _doAfter = null!;
    [Dependency] private SharedActionsSystem _actions = null!;
    [Dependency] private SharedAudioSystem _audio = null!;
    [Dependency] private MCFullInvisibilitySystem _invisibility = null!;

    [SubscribeLocalEvent]
    private void OnToggle(Entity<MCScoutCloakComponent> scout, ref MCScoutCloakEvent args)
    {
        if (_net.IsClient || args.Handled || scout.Comp.Ready > _timing.CurTime)
            return;

        args.Handled = true;
        if (scout.Comp.Expires is not null || scout.Comp.Pending is not null)
        {
            Disable(scout);
            return;
        }

        var work = new DoAfterArgs(EntityManager, scout, scout.Comp.ChargeTime, new MCScoutCloakDoAfterEvent(), scout)
        {
            BreakOnMove = true,
            NeedHand = false,
        };
        if (_doAfter.TryStartDoAfter(work, out var id))
        {
            scout.Comp.Action = args.Action.Owner;
            scout.Comp.Pending = id;
            scout.Comp.ChargingAudio = _audio.PlayPvs(scout.Comp.ChargeSound, scout)?.Entity;
        }
    }

    [SubscribeLocalEvent]
    private void OnCharged(Entity<MCScoutCloakComponent> scout, ref MCScoutCloakDoAfterEvent args)
    {
        if (_net.IsClient || scout.Comp.Pending != args.DoAfter.Id)
            return;

        scout.Comp.Pending = null;
        StopChargeAudio(scout.Comp);
        if (args.Cancelled || args.Handled || !_invisibility.TryStart(scout, out var invisible))
            return;

        args.Handled = true;
        scout.Comp.Expires = _timing.CurTime + scout.Comp.Duration;

        scout.Comp.ActiveInvisibility = invisible;

        _actions.SetToggled(scout.Comp.Action, true);
        _audio.PlayPvs(scout.Comp.ActivateSound, scout);
    }

    [SubscribeLocalEvent]
    private void OnControlChanged(Entity<MCScoutCloakComponent> scout, ref MCMarkerEyeControlChangedEvent args)
    {
        if (_net.IsClient || args.Active)
            return;

        Disable(scout);
    }

    [SubscribeLocalEvent]
    private void OnDetonationStarted(Entity<MCScoutCloakComponent> scout, ref MCUnmannedDetonationStartedEvent args)
    {
        if (!_net.IsClient)
            Disable(scout);
    }

    private void Disable(Entity<MCScoutCloakComponent> scout)
    {
        if (scout.Comp.Pending is { } pending)
        {
            scout.Comp.Pending = null;
            _doAfter.Cancel(pending);
            StopChargeAudio(scout.Comp);
        }

        if (scout.Comp.Expires is null)
            return;

        _invisibility.Stop(scout, scout.Comp.ActiveInvisibility);
        scout.Comp.ActiveInvisibility = null;
        scout.Comp.Expires = null;
        scout.Comp.Ready = _timing.CurTime + scout.Comp.Cooldown;
        _actions.SetToggled(scout.Comp.Action, false);
        _actions.SetCooldown(scout.Comp.Action, _timing.CurTime, scout.Comp.Ready);
        if (!TerminatingOrDeleted(scout))
            _audio.PlayPvs(scout.Comp.DeactivateSound, scout);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<MCScoutCloakComponent> scout, ref ComponentShutdown args)
    {
        if (!_net.IsClient)
            Disable(scout);
    }

    private void StopChargeAudio(MCScoutCloakComponent cloak)
    {
        cloak.ChargingAudio = _audio.Stop(cloak.ChargingAudio);
    }

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<MCScoutCloakComponent>();
        while (query.MoveNext(out var uid, out var cloak))
        {
            if (cloak.Expires <= _timing.CurTime)
            {
                Disable((uid, cloak));
            }
        }
    }
}
