using System.Linq;
using System.Numerics;
using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared._MC.Mob.Stamina;
using Content.Shared._RMC14.Atmos;
using Content.Shared._RMC14.Pulling;
using Content.Shared.ActionBlocker;
using Content.Shared.Damage;
using Content.Shared.Damage.Events;
using Content.Shared.Hands;
using Content.Shared.Interaction.Events;
using Content.Shared.Item;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Slippery;
using Content.Shared.StatusEffectNew;
using Content.Shared.Throwing;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Armor.Modules.Features.Thor;

public sealed class MCModuleThorSystem : EntitySystem
{
    private static readonly SoundSpecifier LockSound =
        new SoundPathSpecifier("/Audio/Machines/boltsdown.ogg");

    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly ActionBlockerSystem _blocker = null!;
    [Dependency] private readonly RMCPullingSystem _pulling = null!;
    [Dependency] private readonly SharedPhysicsSystem _physics = null!;
    [Dependency] private readonly SharedAudioSystem _audio = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCModuleThorComponent, MCArmorModuleActivateEvent>(OnActivate);
        SubscribeLocalEvent<MCModuleThorLockedComponent, ComponentStartup>(OnLockChanged);
        SubscribeLocalEvent<MCModuleThorLockedComponent, ComponentRemove>(OnLockRemoved);
        SubscribeLocalEvent<MCModuleThorLockedComponent, UpdateCanMoveEvent>(OnMoveAttempt);
        SubscribeLocalEvent<MCModuleThorLockedComponent, ChangeDirectionAttemptEvent>(Block);
        SubscribeLocalEvent<MCModuleThorLockedComponent, AttackAttemptEvent>(Block);
        SubscribeLocalEvent<MCModuleThorLockedComponent, ThrowAttemptEvent>(Block);
        SubscribeLocalEvent<MCModuleThorLockedComponent, PickupAttemptEvent>(Block);
        SubscribeLocalEvent<MCModuleThorLockedComponent, DropAttemptEvent>(Block);
        SubscribeLocalEvent<MCModuleThorLockedComponent, ConsciousAttemptEvent>(OnConsciousAttempt);
        SubscribeLocalEvent<MCModuleThorLockedComponent, PullAttemptEvent>(OnPullAttempt);
        SubscribeLocalEvent<MCModuleThorLockedComponent, BeforeDamageChangedEvent>(OnDamage);
        SubscribeLocalEvent<MCModuleThorLockedComponent, BeforeStaminaDamageEvent>(OnStaminaDamage);
        SubscribeLocalEvent<MCModuleThorLockedComponent, MCStaminaDamageAttemptEvent>(OnMCStaminaDamage);
        SubscribeLocalEvent<MCModuleThorLockedComponent, BeforeStatusEffectAddedEvent>(OnStatusEffect);
        SubscribeLocalEvent<MCModuleThorLockedComponent, RMCIgniteAttemptEvent>(Block);
        SubscribeLocalEvent<MCModuleThorLockedComponent, SlipAttemptEvent>(OnSlip);
    }

    private void OnActivate(Entity<MCModuleThorComponent> ent, ref MCArmorModuleActivateEvent args)
    {
        var wearer = args.User;
        if (_net.IsClient || HasComp<MCModuleThorLockedComponent>(wearer))
            return;

        _pulling.TryStopAllPullsFromAndOn(wearer);
        var locked = AddComp<MCModuleThorLockedComponent>(wearer);
        locked.ExpiresAt = _timing.CurTime + ent.Comp.Duration;
        if (TryComp<PhysicsComponent>(wearer, out var body) &&
            body.BodyType is BodyType.Dynamic or BodyType.KinematicController)
        {
            locked.PreviousBodyType = body.BodyType;
            _physics.SetLinearVelocity(wearer, Vector2.Zero, body: body);
            _physics.SetAngularVelocity(wearer, 0f, body: body);
            _physics.TrySetBodyType(wearer, BodyType.Kinematic, body: body);
        }

        _audio.PlayPvs(LockSound, wearer);
        args.Handled = true;
    }

    private void OnLockChanged(Entity<MCModuleThorLockedComponent> ent, ref ComponentStartup args) =>
        _blocker.UpdateCanMove(ent);

    private void OnLockRemoved(Entity<MCModuleThorLockedComponent> ent, ref ComponentRemove args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        if (!_net.IsClient && ent.Comp.PreviousBodyType is { } bodyType &&
            TryComp<PhysicsComponent>(ent, out var body) && body.BodyType == BodyType.Kinematic)
        {
            _physics.TrySetBodyType(ent, bodyType, body: body);
        }

        _blocker.UpdateCanMove(ent);
    }

    private static void Block<T>(Entity<MCModuleThorLockedComponent> ent, ref T args)
        where T : CancellableEntityEventArgs =>
        args.Cancel();

    private static void OnMoveAttempt(Entity<MCModuleThorLockedComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (ent.Comp.LifeStage <= ComponentLifeStage.Running)
            args.Cancel();
    }

    private static void OnConsciousAttempt(Entity<MCModuleThorLockedComponent> ent, ref ConsciousAttemptEvent args) =>
        args.Cancelled = true;

    private static void OnPullAttempt(Entity<MCModuleThorLockedComponent> ent, ref PullAttemptEvent args) =>
        args.Cancelled = true;

    private static void OnDamage(Entity<MCModuleThorLockedComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (args.Damage.DamageDict.Values.Any(amount => amount > 0))
            args.Cancelled = true;
    }

    private static void OnStaminaDamage(Entity<MCModuleThorLockedComponent> ent, ref BeforeStaminaDamageEvent args)
    {
        if (args.Value > 0)
            args.Cancelled = true;
    }

    private static void OnMCStaminaDamage(
        Entity<MCModuleThorLockedComponent> ent, ref MCStaminaDamageAttemptEvent args) =>
        args.Cancelled = true;

    private static void OnStatusEffect(
        Entity<MCModuleThorLockedComponent> ent, ref BeforeStatusEffectAddedEvent args) =>
        args.Cancelled = true;

    private static void OnSlip(Entity<MCModuleThorLockedComponent> ent, ref SlipAttemptEvent args) =>
        args.NoSlip = true;

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<MCModuleThorLockedComponent>();
        while (query.MoveNext(out var uid, out var locked))
        {
            if (now >= locked.ExpiresAt)
                RemCompDeferred<MCModuleThorLockedComponent>(uid);
        }
    }
}
