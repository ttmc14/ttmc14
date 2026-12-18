using Content.Shared._MC.Xeno.Projectiles;
using Content.Shared.Damage;
using Content.Shared.Movement.Systems;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.Boiler.Sizzler;

public sealed class MCXenoSizzlerSystem : MCXenoAbilitySystem
{
    private static readonly EntProtoId RegularSpit = "MCXenoProjectileSizzlerSpit";
    private static readonly EntProtoId WideSmoke = "MCSmokeXenoSizzlerWide";
    private const string Burn = "MCBurn";

    [Dependency] private readonly DamageableSystem _damage = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCXenoSizzlerComponent, MCXenoSizzlerSteamRushActionEvent>(OnSteamRush);
        SubscribeLocalEvent<MCXenoSizzlerComponent, MCXenoSizzlerSmokescreenActionEvent>(OnSmokescreen);
        SubscribeLocalEvent<MCXenoSizzlerComponent, AmmoShotEvent>(OnSpit);
        SubscribeLocalEvent<MCXenoSteamRushComponent, ComponentStartup>(OnRushStartup);
        SubscribeLocalEvent<MCXenoSteamRushComponent, ComponentRemove>(OnRushRemove);
        SubscribeLocalEvent<MCXenoSteamRushComponent, RefreshMovementSpeedModifiersEvent>(OnRushSpeed);
        SubscribeLocalEvent<MCXenoSteamRushComponent, MeleeHitEvent>(OnRushHit);
    }

    private void OnSteamRush(Entity<MCXenoSizzlerComponent> sizzler, ref MCXenoSizzlerSteamRushActionEvent args)
    {
        if (args.Handled || !TryUseAction(sizzler, args.Action))
            return;

        args.Handled = true;

        if (Net.IsServer)
            EnsureComp<MCXenoSteamRushComponent>(sizzler).ExpiresAt = _timing.CurTime + TimeSpan.FromSeconds(1.5);
    }

    private void OnRushStartup(Entity<MCXenoSteamRushComponent> sizzler, ref ComponentStartup args)
    {
        _movement.RefreshMovementSpeedModifiers(sizzler);
    }

    private void OnRushRemove(Entity<MCXenoSteamRushComponent> sizzler, ref ComponentRemove args)
    {
        _movement.RefreshMovementSpeedModifiers(sizzler);
    }

    private void OnRushSpeed(Entity<MCXenoSteamRushComponent> sizzler, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(1.5f, 1.5f);
    }

    private void OnRushHit(Entity<MCXenoSteamRushComponent> sizzler, ref MeleeHitEvent args)
    {
        if (Net.IsClient || _timing.CurTime >= sizzler.Comp.ExpiresAt)
            return;

        foreach (var target in args.HitEntities)
        {
            if (!ValidateTarget(sizzler, target))
                continue;

            var damage = new DamageSpecifier { DamageDict = { [Burn] = 10 } };
            _damage.TryChangeDamage(target, damage, origin: sizzler, tool: sizzler);
            sizzler.Comp.ExpiresAt = _timing.CurTime + TimeSpan.FromSeconds(2.5);
        }
    }

    private void OnSmokescreen(Entity<MCXenoSizzlerComponent> sizzler, ref MCXenoSizzlerSmokescreenActionEvent args)
    {
        if (args.Handled || !TryUseAction(sizzler, args.Action))
            return;

        args.Handled = true;

        if (Net.IsServer)
            sizzler.Comp.SmokeExpiresAt = _timing.CurTime + TimeSpan.FromSeconds(1.5);
    }

    private void OnSpit(Entity<MCXenoSizzlerComponent> sizzler, ref AmmoShotEvent args)
    {
        if (Net.IsClient || _timing.CurTime >= sizzler.Comp.SmokeExpiresAt)
            return;

        foreach (var projectile in args.FiredProjectiles)
        {
            if (MetaData(projectile).EntityPrototype?.ID != RegularSpit.Id)
                continue;

            if (!TryComp<MCXenoSpawnAcidSprayOnTerminatingComponent>(projectile, out var smoke))
                continue;

            smoke.Spawn = WideSmoke;
            Dirty(projectile, smoke);
            sizzler.Comp.SmokeExpiresAt = TimeSpan.Zero;
            break;
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (Net.IsClient)
            return;

        var query = EntityQueryEnumerator<MCXenoSteamRushComponent>();
        while (query.MoveNext(out var sizzler, out var rush))
        {
            if (_timing.CurTime >= rush.ExpiresAt || IsDead(sizzler))
                RemCompDeferred<MCXenoSteamRushComponent>(sizzler);
        }
    }
}
