using Content.Shared._MC.Knockback;
using Content.Shared._MC.Xeno.Abilities.Defender.Crest;
using Content.Shared._MC.Xeno.Abilities.Defender.Fortify;
using Content.Shared.Damage;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.Defender.SteelHeadbutt;

public sealed class MCXenoSteelHeadbuttSystem : MCXenoAbilitySystem
{
    [Dependency] private readonly DamageableSystem _damage = null!;
    [Dependency] private readonly MCKnockbackSystem _knockback = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCXenoSteelHeadbuttComponent, MCXenoSteelHeadbuttActionEvent>(OnHeadbutt);
    }

    private void OnHeadbutt(Entity<MCXenoSteelHeadbuttComponent> defender, ref MCXenoSteelHeadbuttActionEvent args)
    {
        if (args.Handled || !HasComp<HumanoidAppearanceComponent>(args.Target))
            return;

        var crested = TryComp<MCXenoCrestComponent>(defender, out var crest) && crest.Lowered;
        var fortified = TryComp<MCXenoFortifyComponent>(defender, out var fortify) && fortify.Fortified;
        if (!_interaction.InRangeUnobstructed(defender.Owner, args.Target, crested || fortified ? 1f : 2f))
        {
            _popup.PopupClient(Loc.GetString("mc-xeno-steel-headbutt-range"), defender, defender);
            return;
        }

        if (!TryUseAction(defender, args.Action, args.Target))
            return;

        args.Handled = true;

        if (Net.IsClient)
            return;

        var target = args.Target;
        var damage = crested ? defender.Comp.CrestDamage : defender.Comp.Damage;
        var knockback = crested || fortified ? 3f : 1f;
        var offset = _transform.GetWorldPosition(target) - _transform.GetWorldPosition(defender);
        if (offset.LengthSquared() <= 1f)
        {
            Strike(defender, target, damage, knockback);
            return;
        }

        _knockback.Knockback(defender, offset, offset.Length() - 0.75f, 8f);
        var owner = defender.Owner;
        Timer.Spawn(TimeSpan.FromSeconds(0.18), () => Strike(owner, target, damage, knockback));
    }

    private void Strike(EntityUid defender, EntityUid target, DamageSpecifier damage, float knockback)
    {
        if (TerminatingOrDeleted(defender) || TerminatingOrDeleted(target) || IsDead(defender) ||
            !ValidateTarget(defender, target) || !_interaction.InRangeUnobstructed(defender, target, 1.25f))
        {
            return;
        }

        _damage.TryChangeDamage(target, damage, origin: defender, tool: defender);
        _knockback.KnockbackFrom(target, defender, knockback, 5f);
        RaiseEffect(defender, target);
    }
}
