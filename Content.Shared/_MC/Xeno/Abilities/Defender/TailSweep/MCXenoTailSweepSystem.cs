using Content.Shared._MC.Knockback;
using Content.Shared._MC.Mob.Stamina;
using Content.Shared._MC.StatusEffects.Stun;
using Content.Shared._MC.Xeno.Abilities.Defender.Crest;
using Content.Shared._MC.Xeno.Abilities.Defender.Fortify;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared.Damage;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;

namespace Content.Shared._MC.Xeno.Abilities.Defender.TailSweep;

public sealed class MCXenoTailSweepSystem : MCXenoAbilitySystem
{
    [Dependency] private readonly DamageableSystem _damage = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly MCKnockbackSystem _knockback = null!;
    [Dependency] private readonly MCStunSystem _stun = null!;
    [Dependency] private readonly MCStaminaSystem _stamina = null!;
    [Dependency] private readonly SharedAudioSystem _audio = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCXenoTailSweepComponent, MCXenoTailSweepActionEvent>(OnTailSweep);
    }

    private void OnTailSweep(Entity<MCXenoTailSweepComponent> defender, ref MCXenoTailSweepActionEvent args)
    {
        if (args.Handled)
            return;

        if (TryComp<MCXenoFortifyComponent>(defender, out var fortify) && fortify.Fortified)
        {
            _popup.PopupClient(Loc.GetString("mc-xeno-tail-sweep-fortified"), defender, defender);
            return;
        }

        var cost = TryComp<MCXenoCrestComponent>(defender, out var crest) && crest.Lowered ? 70 : 35;
        if (!_plasma.HasPlasma(defender, cost))
        {
            _popup.PopupClient(Loc.GetString("mc-xeno-defender-no-plasma"), defender, defender);
            return;
        }

        _plasma.RemovePlasma(defender.Owner, cost);
        args.Handled = true;
        _audio.PlayPredicted(defender.Comp.Sound, defender, defender);

        if (Net.IsClient)
            return;

        foreach (var target in _lookup.GetEntitiesInRange<MobStateComponent>(
                     Transform(defender).Coordinates, defender.Comp.Range))
        {
            if (target.Owner == defender.Owner || !ValidateTarget(defender, target.Owner))
                continue;

            if (!_interaction.InRangeUnobstructed(defender.Owner, target.Owner, defender.Comp.Range))
                continue;

            _damage.TryChangeDamage(target.Owner, defender.Comp.Damage, origin: defender, tool: defender);
            _stamina.ApplyDamage(target.Owner, defender.Comp.Damage.GetTotal().Float());
            _knockback.KnockbackFrom(target.Owner, defender, 1f, 5f);
            _stun.Paralyze(target.Owner, TimeSpan.FromSeconds(0.5));
            RaiseEffect(defender, target.Owner);
        }
    }
}
