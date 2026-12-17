using System.Linq;
using System.Numerics;
using Content.Shared._MC.Armor.Modules.Core.Events;
using Content.Shared.Damage;
using Content.Shared.Examine;
using Content.Shared.Mobs;
using Content.Shared.Movement.Components;
using Content.Shared.Physics;
using Content.Shared.Projectiles;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Armor.Modules.Features.Loki;

public sealed class MCModuleLokiSystem : EntitySystem
{
    private const CollisionGroup WallMask = CollisionGroup.MobMask;

    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly IRobustRandom _random = null!;
    [Dependency] private readonly SharedContainerSystem _container = null!;
    [Dependency] private readonly SharedStealthSystem _stealth = null!;
    [Dependency] private readonly ExamineSystemShared _examine = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly SharedPhysicsSystem _physics = null!;
    [Dependency] private readonly MetaDataSystem _metaData = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCModuleLokiComponent, MCArmorModuleActivateEvent>(OnActivate);
        SubscribeLocalEvent<MCModuleLokiCloakComponent, ComponentShutdown>(OnCloakShutdown);
        SubscribeLocalEvent<MCModuleLokiCloakComponent, MobStateChangedEvent>(OnCloakedStateChanged);
        SubscribeLocalEvent<MCLokiDecoyComponent, PreventCollideEvent>(OnDecoyProjectile);
        SubscribeLocalEvent<MCLokiDecoyComponent, BeforeDamageChangedEvent>(OnDecoyDamage);
        SubscribeLocalEvent<MCLokiDecoyComponent, ExaminedEvent>(OnDecoyExamined);
    }

    private void OnActivate(Entity<MCModuleLokiComponent> ent, ref MCArmorModuleActivateEvent args)
    {
        var user = args.User;
        if (_net.IsClient || _container.IsEntityOrParentInContainer(user) ||
            HasComp<StealthComponent>(user) || HasComp<MCModuleLokiCloakComponent>(user))
            return;

        var now = _timing.CurTime;
        var origin = Transform(user).Coordinates;
        var facing = Transform(user).LocalRotation;
        var speed = TryComp<MovementSpeedModifierComponent>(user, out var movement)
            ? movement.CurrentWalkSpeed
            : MovementSpeedModifierComponent.DefaultBaseWalkSpeed;

        for (var i = 0; i < ent.Comp.DecoyCount; i++)
        {
            var spread = (i - (ent.Comp.DecoyCount - 1) * 0.5f) * 65f;
            var heading = facing + Angle.FromDegrees(spread);
            var decoy = Spawn(ent.Comp.Decoy, origin);
            var projection = Comp<MCLokiDecoyComponent>(decoy);
            projection.Source = user;
            projection.Origin = origin;
            projection.Speed = speed;
            var distance = MathF.Min(projection.RoamRadius, _random.NextFloat(0.8f, 1.4f));
            projection.Destination = origin.Offset(heading.ToWorldVec() * distance);
            Dirty(decoy, projection);
            _metaData.SetEntityName(decoy, Name(user));
        }

        var cloak = AddComp<MCModuleLokiCloakComponent>(user);
        cloak.ExpiresAt = now + ent.Comp.Duration;
        cloak.Stealth = AddComp<StealthComponent>(user);
        _stealth.SetVisibility(user, -0.9f, cloak.Stealth);
        args.Handled = true;
    }

    private void OnCloakShutdown(Entity<MCModuleLokiCloakComponent> ent, ref ComponentShutdown args)
    {
        if (_net.IsClient || TerminatingOrDeleted(ent) ||
            !TryComp<StealthComponent>(ent, out var stealth) || stealth != ent.Comp.Stealth)
            return;

        RemComp<StealthComponent>(ent);
    }

    private void OnCloakedStateChanged(Entity<MCModuleLokiCloakComponent> ent, ref MobStateChangedEvent args)
    {
        if (!_net.IsClient && args.NewMobState != MobState.Alive)
            RemCompDeferred<MCModuleLokiCloakComponent>(ent);
    }

    private void OnDecoyProjectile(Entity<MCLokiDecoyComponent> ent, ref PreventCollideEvent args)
    {
        if (!HasComp<ProjectileComponent>(args.OtherEntity))
            return;

        args.Cancelled = true;
        Flicker(ent);
    }

    private void OnDecoyDamage(Entity<MCLokiDecoyComponent> ent, ref BeforeDamageChangedEvent args)
    {
        args.Cancelled = true;
        Flicker(ent);
    }

    private void OnDecoyExamined(Entity<MCLokiDecoyComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Source is { } source && Exists(source))
            args.PushMessage(_examine.GetExamineText(source, args.Examiner));
    }

    private void Flicker(Entity<MCLokiDecoyComponent> ent)
    {
        if (_net.IsClient || ent.Comp.FlickerUntil > _timing.CurTime)
            return;

        ent.Comp.FlickerUntil = _timing.CurTime + TimeSpan.FromSeconds(0.5);
        Dirty(ent);
    }

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var now = _timing.CurTime;
        var cloaks = EntityQueryEnumerator<MCModuleLokiCloakComponent>();
        while (cloaks.MoveNext(out var wearer, out var cloak))
        {
            if (now >= cloak.ExpiresAt)
                RemCompDeferred<MCModuleLokiCloakComponent>(wearer);
        }

        var decoys = EntityQueryEnumerator<MCLokiDecoyComponent, PhysicsComponent, TransformComponent>();
        while (decoys.MoveNext(out var decoy, out var component, out var body, out var transform))
        {
            if (transform.MapID == MapId.Nullspace)
                continue;

            SteerDecoy((decoy, component, body, transform), now, frameTime);
        }
    }

    private void SteerDecoy(
        Entity<MCLokiDecoyComponent, PhysicsComponent, TransformComponent> ent, TimeSpan now, float frameTime)
    {
        var decoy = ent.Comp1;
        if (decoy.Destination is null && now < decoy.ResumeAt)
            return;

        var map = ent.Comp3.MapID;
        if (decoy.Destination is not { } destination)
        {
            var offset = _random.NextAngle().ToWorldVec() * _random.NextFloat(0f, decoy.RoamRadius);
            destination = decoy.Origin.Offset(offset);
            decoy.Destination = destination;
        }

        var target = _transform.ToMapCoordinates(destination, logError: false);
        var position = _transform.GetWorldPosition(ent.Comp3);
        var delta = target.Position - position;
        var distance = delta.Length();
        if (target.MapId == map && distance > 0.08f && frameTime > 0f)
        {
            var direction = delta / distance;
            var speed = MathF.Min(decoy.Speed, distance / frameTime);
            if (IsPathClear(ent, map, position, direction, 0.32f + speed * frameTime))
            {
                if (ent.Comp2.LinearVelocity == Vector2.Zero)
                {
                    _transform.SetWorldRotation(ent.Comp3, Angle.FromWorldVec(direction));
                }

                _physics.SetLinearVelocity(ent, direction * speed, body: ent.Comp2);
                return;
            }
        }

        _physics.SetLinearVelocity(ent, Vector2.Zero, body: ent.Comp2);
        decoy.Destination = null;
        decoy.ResumeAt = now + TimeSpan.FromSeconds(_random.NextFloat(0.9f, 2.4f));
    }

    private bool IsPathClear(EntityUid decoy, MapId map, Vector2 origin, Vector2 direction, float distance) =>
        !_physics.IntersectRay(map, new CollisionRay(origin, direction, (int)WallMask), distance, decoy).Any();
}
