using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;

namespace Content.Shared._MC.Xeno.Abilities.Praetorian.Dancer;

public sealed partial class MCXenoDancerSystem
{
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;

    private void OnBatonPass(Entity<MCXenoDancerComponent> dancer, ref MCXenoDancerBatonPassActionEvent args)
    {
        if (args.Handled)
            return;

        const int cost = 150;
        if (!_plasma.HasPlasma(dancer, cost))
        {
            _popup.PopupClient(Loc.GetString("mc-xeno-primordial-shot-no-plasma"), dancer, dancer);
            return;
        }

        args.Handled = true;
        if (Net.IsClient)
            return;

        _plasma.RemovePlasma(dancer.Owner, cost);
        foreach (var ally in _lookup.GetEntitiesInRange<MobStateComponent>(Transform(dancer).Coordinates, 1.5f))
        {
            if (ally.Owner == dancer.Owner || !IsLivingHiveMember(dancer, ally.Owner) ||
                !_interaction.InRangeUnobstructed(dancer.Owner, ally.Owner, 1.5f) ||
                !TryComp<MovementSpeedModifierComponent>(ally, out var speed))
            {
                continue;
            }

            var boost = EnsureComp<MCXenoBatonPassComponent>(ally);
            boost.ExpiresAt = _timing.CurTime + TimeSpan.FromSeconds(6);
            boost.Multiplier = speed.BaseSprintSpeed switch
            {
                >= 4.5f => 1.1f,
                >= 4f => 1.2f,
                _ => 1.4f,
            };
            Dirty(ally.Owner, boost);
            _movement.RefreshMovementSpeedModifiers(ally);
            _popup.PopupEntity(Loc.GetString("mc-xeno-baton-pass"), ally, ally);
        }
    }

    private void OnBatonPassSpeed(Entity<MCXenoBatonPassComponent> ally, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(ally.Comp.Multiplier, ally.Comp.Multiplier);
    }

    private void OnBatonPassRemove(Entity<MCXenoBatonPassComponent> ally, ref ComponentRemove args)
    {
        if (!TerminatingOrDeleted(ally))
            _movement.RefreshMovementSpeedModifiers(ally);
    }

    private void UpdateBatonPass()
    {
        var query = EntityQueryEnumerator<MCXenoBatonPassComponent>();
        while (query.MoveNext(out var ally, out var boost))
        {
            if (_timing.CurTime >= boost.ExpiresAt || IsDead(ally))
                RemCompDeferred<MCXenoBatonPassComponent>(ally);
        }
    }
}
