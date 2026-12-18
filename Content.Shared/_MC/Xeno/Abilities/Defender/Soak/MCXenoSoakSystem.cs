using Content.Shared._MC.Damage.Extensions;
using Content.Shared._MC.Xeno.Sunder;
using Content.Shared.Damage;
using Content.Shared.Popups;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.Defender.Soak;

public sealed class MCXenoSoakSystem : MCXenoAbilitySystem<MCXenoSoakComponent, MCXenoSoakActionEvent>
{
    [Dependency] private readonly DamageableSystem _damage = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly MCXenoSunderSystem _sunder = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCXenoSoakComponent, DamageChangedEvent>(OnDamageChanged);
    }

    protected override void OnUse(Entity<MCXenoSoakComponent> defender, ref MCXenoSoakActionEvent args)
    {
        if (Net.IsClient)
            return;

        defender.Comp.DamageTaken = 0;
        defender.Comp.ExpiresAt = _timing.CurTime + defender.Comp.Duration;
        _popup.PopupEntity(Loc.GetString("mc-xeno-soak-start"), defender, defender);
    }

    private void OnDamageChanged(Entity<MCXenoSoakComponent> defender, ref DamageChangedEvent args)
    {
        if (Net.IsClient || defender.Comp.ExpiresAt is not { } expiresAt || _timing.CurTime >= expiresAt)
            return;

        if (!args.DamageIncreased || args.DamageDelta is not { } delta || delta.GetTotal() <= 0)
            return;

        defender.Comp.DamageTaken += delta.GetTotal();
        if (defender.Comp.DamageTaken < defender.Comp.DamageThreshold)
            return;

        defender.Comp.ExpiresAt = null;
        if (IsDead(defender) || !TryComp<DamageableComponent>(defender, out var damageable))
            return;

        var total = damageable.TotalDamage;
        if (total > 0)
        {
            var fraction = Math.Min(1f, defender.Comp.Healing.Float() / total.Float());
            _damage.TryHealDamageExt(defender, damageable.Damage * fraction, damageable);
        }

        _sunder.AddSunder(defender.Owner, -25);
        _popup.PopupEntity(Loc.GetString("mc-xeno-soak-success"), defender, defender);
    }
}
