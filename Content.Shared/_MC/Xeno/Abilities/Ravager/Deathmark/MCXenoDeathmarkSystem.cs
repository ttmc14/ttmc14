using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared.Damage;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.Ravager.Deathmark;

public sealed class MCXenoDeathmarkSystem : EntitySystem
{
    private const float Goal = 400f;

    [Dependency] private readonly DamageableSystem _damage = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly MobStateSystem _mobs = null!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoDeathmarkComponent, MCXenoDeathmarkActionEvent>(OnActivate);
        SubscribeLocalEvent<MCXenoDeathmarkComponent, DamageInflictedEvent>(OnDamage);
        SubscribeLocalEvent<MCXenoDeathmarkComponent, RefreshMovementSpeedModifiersEvent>(OnSpeed);
    }

    private void OnActivate(Entity<MCXenoDeathmarkComponent> ravager, ref MCXenoDeathmarkActionEvent args)
    {
        if (args.Handled || ravager.Comp.Active)
            return;

        args.Handled = true;
        if (_net.IsClient)
            return;

        ravager.Comp.Active = true;
        ravager.Comp.Damage = 0f;
        ravager.Comp.Action = args.Action;
        ravager.Comp.NextMessage = _timing.CurTime;
        ravager.Comp.ExpiresAt = _timing.CurTime + TimeSpan.FromSeconds(40);
        Dirty(ravager);
        _movement.RefreshMovementSpeedModifiers(ravager);
        _plasma.RegenPlasmaMax(ravager);
        _popup.PopupEntity(Loc.GetString("mc-xeno-deathmark-start"), ravager, ravager);
    }

    private void OnDamage(Entity<MCXenoDeathmarkComponent> ravager, ref DamageInflictedEvent args)
    {
        if (_net.IsClient || !ravager.Comp.Active || args.Victim == ravager.Owner ||
            args.Tool != ravager.Owner || !HasComp<HumanoidAppearanceComponent>(args.Victim) ||
            _mobs.IsDead(args.Victim) || _hive.FromSameHive(ravager.Owner, args.Victim))
        {
            return;
        }

        ravager.Comp.Damage += args.Delta.GetTotal().Float();
        if (_timing.CurTime < ravager.Comp.NextMessage)
            return;

        ravager.Comp.NextMessage = _timing.CurTime + TimeSpan.FromSeconds(2);
        var percent = (int) MathF.Round(ravager.Comp.Damage / Goal * 100f);
        _popup.PopupEntity(Loc.GetString("mc-xeno-deathmark-progress", ("percent", percent)), ravager, ravager);
    }

    private void OnSpeed(Entity<MCXenoDeathmarkComponent> ravager, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ravager.Comp.Active)
            args.ModifySpeed(1.35f, 1.35f);
    }

    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<MCXenoDeathmarkComponent>();
        while (query.MoveNext(out var uid, out var mark))
        {
            if (!mark.Active)
                continue;

            var ended = _mobs.IsDead(uid) || TerminatingOrDeleted(mark.Action);
            if (!ended && _timing.CurTime < mark.ExpiresAt)
                continue;

            mark.Active = false;
            mark.Action = null;
            Dirty(uid, mark);
            _movement.RefreshMovementSpeedModifiers(uid);

            if (ended)
                continue;

            var success = mark.Damage >= Goal;
            var text = success ? "mc-xeno-deathmark-success" : "mc-xeno-deathmark-failure";
            _popup.PopupEntity(Loc.GetString(text, ("damage", (int) mark.Damage)), uid, uid);
            if (success)
                continue;

            var damage = new DamageSpecifier { DamageDict = { ["MCBrute"] = 999 } };
            _damage.TryChangeDamage(uid, damage, ignoreResistances: true);
        }
    }
}
