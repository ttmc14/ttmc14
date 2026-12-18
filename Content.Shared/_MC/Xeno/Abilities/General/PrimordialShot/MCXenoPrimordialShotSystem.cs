using System.Numerics;
using Content.Shared._MC.Xeno.Heal;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._MC.Xeno.Spit;
using Content.Shared.Actions;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Popups;
using Content.Shared.Throwing;
using Robust.Shared.Map;
using Robust.Shared.Network;

namespace Content.Shared._MC.Xeno.Abilities.General.PrimordialShot;

public sealed class MCXenoPrimordialShotSystem : EntitySystem
{
    [Dependency] private readonly DamageableSystem _damage = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCXenoHealSystem _heal = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly MCSharedXenoSpitSystem _spit = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;
    [Dependency] private readonly ThrowingSystem _throwing = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoPrimordialShooterComponent, MCXenoPrimordialShotActionEvent>(OnShoot);
        SubscribeLocalEvent<MCXenoPrimordialShooterComponent, MCXenoPrimordialShotDoAfterEvent>(OnReady);
    }

    private void OnShoot(Entity<MCXenoPrimordialShooterComponent> xeno, ref MCXenoPrimordialShotActionEvent args)
    {
        if (args.Handled || !CheckPlasma(xeno, args.PlasmaCost) ||
            !_spit.TryGetShotCoordinates(xeno, args.Target, out var origin, out var target))
        {
            return;
        }

        if (args.Windup <= TimeSpan.Zero)
        {
            args.Handled = true;
            Fire(xeno, args, origin, target);
            return;
        }

        var finish = new MCXenoPrimordialShotDoAfterEvent(GetNetEntity(args.Action), GetNetCoordinates(args.Target));
        var doAfter = new DoAfterArgs(EntityManager, xeno, args.Windup, finish, xeno)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            RequireCanInteract = true,
        };
        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnReady(Entity<MCXenoPrimordialShooterComponent> xeno, ref MCXenoPrimordialShotDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || _actions.GetAction(GetEntity(args.Action), false) is not { } action ||
            action.Comp.AttachedEntity != xeno.Owner ||
            _actions.GetEvent(action) is not MCXenoPrimordialShotActionEvent shot ||
            !CheckPlasma(xeno, shot.PlasmaCost) ||
            !_spit.TryGetShotCoordinates(xeno, GetCoordinates(args.Aim), out var origin, out var target))
        {
            return;
        }

        args.Handled = true;
        _actions.StartUseDelay(action.AsNullable());
        Fire(xeno, shot, origin, target);
    }

    private bool CheckPlasma(EntityUid xeno, int cost)
    {
        if (_plasma.HasPlasma(xeno, cost))
            return true;

        _popup.PopupClient(Loc.GetString("mc-xeno-primordial-shot-no-plasma"), xeno, xeno);
        return false;
    }

    private void Fire(EntityUid xeno, MCXenoPrimordialShotActionEvent shot, MapCoordinates origin, MapCoordinates target)
    {
        if (_net.IsClient)
            return;

        var fraction = shot.HealthAndPlasmaFraction;
        var cost = fraction > 0f ? _plasma.GetPlasma(xeno) * fraction : shot.PlasmaCost;
        _plasma.RemovePlasma(xeno, cost);

        if (shot.Throw)
        {
            var item = Spawn(shot.Projectile, origin);
            _hive.SetSameHive(xeno, item);
            var delta = target.Position - origin.Position;
            _throwing.TryThrow(item, Vector2.Normalize(delta) * MathF.Min(delta.Length(), shot.Range), shot.Speed,
                xeno, recoil: false, compensateFriction: true);
        }
        else
        {
            _spit.Shoot(xeno, origin, target, shot.Projectile, 1, Angle.Zero, shot.Speed, fixedDistance: shot.Range);
        }

        if (fraction <= 0f)
            return;

        var healthCost = MathF.Max(0f, _heal.GetHealth(xeno)) * fraction;
        var damage = new DamageSpecifier { DamageDict = { ["MCBrute"] = FixedPoint2.New(healthCost) } };
        _damage.TryChangeDamage(xeno, damage, ignoreResistances: true, origin: xeno);
    }
}
