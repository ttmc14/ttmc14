using Content.Shared._MC.Aura;
using Content.Shared._MC.Xeno.Abilities.Drone.EssenceLink;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly.Components;
using Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly.Events;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._RMC14.Actions;
using Content.Shared._RMC14.Atmos;
using Content.Shared._RMC14.Emote;
using Content.Shared._RMC14.Hands;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.Drone.ResinJelly;

public sealed partial class MCXenoResinJellySystem : MCXenoAbilitySystem
{
    private const string AuraLayer = "resin-jelly";
    private static readonly TimeSpan SharedCoatingDuration = TimeSpan.FromSeconds(15);

    [Dependency] private readonly INetManager _net = null!;

    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private IGameTiming _timing = null!;
    [Dependency] private MCXenoEssenceLinkSystem _links = null!;
    [Dependency] private readonly SharedHandsSystem _hands = null!;

    [Dependency] private readonly MCAuraSystem _aura = null!;
    [Dependency] private readonly SharedRMCActionsSystem _rmcActions = null!;
    [Dependency] private readonly SharedRMCEmoteSystem _rmcEmote = null!;
    [Dependency] private readonly SharedRMCFlammableSystem _rmcFlammable = null!;

    [Dependency] private readonly MCSharedXenoHiveSystem _mcXenoHive = null!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCXenoCreateResinJellyComponent, MCXenoCreateResinJellyActionEvent>(OnCreateActionEvent);

        SubscribeLocalEvent<MCXenoResinJellyComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<MCXenoResinJellyComponent, ActivateInWorldEvent>(OnPickupAttempt, after: [ typeof(RMCHandsSystem) ]);

        SubscribeLocalEvent<MCXenoResinJellyFireproofComponent, ComponentShutdown>(OnFireproofShutdown);
        SubscribeLocalEvent<MCXenoResinJellyFireproofComponent, RMCIgniteAttemptEvent>(OnFireproofIgniteAttempt);
        SubscribeLocalEvent<MCXenoResinJellyFireproofComponent, RMCGetFireImmunityEvent>(OnFireproofGetFireImmunity);
    }

    private void OnCreateActionEvent(Entity<MCXenoCreateResinJellyComponent> entity, ref MCXenoCreateResinJellyActionEvent args)
    {
        if (args.Handled)
            return;

        if (_hands.GetActiveHand(entity.Owner) is not { } handId)
            return;

        if (_hands.GetHeldItem(entity.Owner, handId) is not null)
            return;

        if (!_rmcActions.TryUseAction(entity, args.Action, entity))
            return;

        args.Handled = true;

        if (_net.IsClient)
            return;

        var instance = Spawn(entity.Comp.ProtoId, Transform(entity).Coordinates);
        _mcXenoHive.SetSameHive(entity.Owner, instance);
        _hands.TryPickup(entity, instance, handId, false, false);
    }

    private void OnAfterInteract(Entity<MCXenoResinJellyComponent> entity, ref AfterInteractEvent args)
    {
        if (!args.CanReach || args.Target is not { } target)
            return;

        if (!Targets.IsMob(target))
            return;

        TryApply(entity, args.User, target);
    }

    private void OnPickupAttempt(Entity<MCXenoResinJellyComponent> entity, ref ActivateInWorldEvent args)
    {
        TryApply(entity, args.User, args.User);
    }

    [SubscribeLocalEvent]
    private void OnAfterInteractDoAfter(
        Entity<MCXenoResinJellyComponent> entity,
        ref MCXenoResinJellyConsumeDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target || !CanApply(entity, args.User, target))
            return;

        args.Handled = true;
        ApplyCoating(entity, target, entity.Comp.Duration);
        _rmcEmote.TryEmoteWithChat(target, entity.Comp.Emote);
        _rmcFlammable.Extinguish(target);

        if (_net.IsClient)
            return;

        if (_links.GetActivePartner(target) is { } partner)
        {
            ApplyCoating(entity, partner, SharedCoatingDuration);
        }

        Del(entity);
    }

    private void ApplyCoating(Entity<MCXenoResinJellyComponent> jelly, EntityUid target, TimeSpan duration)
    {
        _aura.Set(target, AuraLayer, jelly.Comp.Aura);
        var coating = EnsureComp<MCXenoResinJellyFireproofComponent>(target);
        var expires = _timing.CurTime + duration;
        if (coating.Expires is not { } previous || expires > previous)
        {
            coating.Expires = expires;
        }
    }

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<MCXenoResinJellyFireproofComponent>();
        while (query.MoveNext(out var uid, out var coating))
        {
            if (coating.Expires is { } expires && _timing.CurTime >= expires)
            {
                RemComp<MCXenoResinJellyFireproofComponent>(uid);
            }
        }
    }

    private void OnFireproofShutdown(Entity<MCXenoResinJellyFireproofComponent> entity, ref ComponentShutdown args)
    {
        _aura.Remove(entity, AuraLayer);
    }

    private void OnFireproofIgniteAttempt(Entity<MCXenoResinJellyFireproofComponent> entity, ref RMCIgniteAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnFireproofGetFireImmunity(Entity<MCXenoResinJellyFireproofComponent> ent, ref RMCGetFireImmunityEvent args)
    {
        args.Immune = true;
        args.Ignite = false;
    }

    /// <summary>
    /// Checks whether the user and recipient are eligible to apply and receive this jelly.
    /// </summary>
    public bool CanApply(Entity<MCXenoResinJellyComponent> entity, EntityUid user, EntityUid target)
    {
        return Targets.IsXeno(user) && Targets.IsXeno(target) &&
            !HasComp<MCXenoResinJellyFireproofComponent>(target) && _mcXenoHive.FromSameHive(entity.Owner, user) &&
            _mcXenoHive.FromSameHive(user, target);
    }

    /// <summary>
    /// Starts applying jelly that the user can already reach.
    /// </summary>
    public bool TryApply(Entity<MCXenoResinJellyComponent> entity, EntityUid user, EntityUid target)
    {
        if (!CanApply(entity, user, target))
            return false;

        var applyDuration = user == target ? entity.Comp.DelaySelf : entity.Comp.DelayOther;

        var ev = new MCXenoResinJellyConsumeDoAfterEvent();
        var doAfter = new DoAfterArgs(EntityManager, user, applyDuration, ev, entity, target)
        {
            NeedHand = true,
            BreakOnMove = true,
            RequireCanInteract = true,
        };

        return _doAfter.TryStartDoAfter(doAfter);
    }
}
