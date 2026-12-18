using System.Diagnostics.CodeAnalysis;
using Content.Shared._RMC14.Xenonids.Acid;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.General.Corrosion;

public sealed class MCXenoCorrosionSystem : MCXenoAbilitySystem
{
    [Dependency] private readonly DamageableSystem _damage = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCXenoCorrosionComponent, MCXenoCorrodeActionEvent>(OnCorrode);
        SubscribeLocalEvent<MCXenoCorrosionComponent, MCXenoCorrodeDoAfterEvent>(OnCorrodeFinished);
    }

    private void OnCorrode(Entity<MCXenoCorrosionComponent> xeno, ref MCXenoCorrodeActionEvent args)
    {
        if (args.Handled || !CanCorrode(xeno, args.Target, args.Strength, out var target) ||
            !CanUseAction(xeno, args.Action))
        {
            return;
        }

        var action = GetNetEntity(args.Action);
        var finish = new MCXenoCorrodeDoAfterEvent(action, args.Strength, args.Duration, args.DamagePerSecond);
        var doAfter = new DoAfterArgs(EntityManager, xeno, target.TimeToApply, finish, xeno, args.Target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            RequireCanInteract = true,
        };
        if (_doAfter.TryStartDoAfter(doAfter))
            args.Handled = true;
    }

    private void OnCorrodeFinished(Entity<MCXenoCorrosionComponent> xeno, ref MCXenoCorrodeDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target ||
            !CanCorrode(xeno, target, args.Strength, out var corrodible) ||
            !TryUseAction(xeno, GetEntity(args.Action)))
        {
            return;
        }

        args.Handled = true;
        if (Net.IsClient)
            return;

        var corrosion = EnsureComp<MCXenoCorrodingComponent>(target);
        corrosion.ExpiresAt = _timing.CurTime + args.Duration * corrodible.MeltTimeMult;
        corrosion.NextTick = _timing.CurTime;
        corrosion.Source = xeno.Owner;
        corrosion.Damage = new DamageSpecifier { DamageDict = { ["MCBurn"] = args.DamagePerSecond } };
    }

    private bool CanCorrode(
        EntityUid xeno,
        EntityUid target,
        XenoAcidStrength strength,
        [NotNullWhen(true)] out CorrodibleComponent? corrodible)
    {
        return TryComp(target, out corrodible) &&
               corrodible.IsCorrodible &&
               corrodible.MinimumAcidStrength <= strength &&
               !HasComp<MCXenoCorrodingComponent>(target) &&
               (IsDamageable(target) || HasComp<ItemComponent>(target)) &&
               _interaction.InRangeUnobstructed(xeno, target);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (Net.IsClient)
            return;

        var time = _timing.CurTime;
        var query = EntityQueryEnumerator<MCXenoCorrodingComponent>();
        while (query.MoveNext(out var target, out var corrosion))
        {
            if (time >= corrosion.ExpiresAt)
            {
                if (!IsDamageable(target) && HasComp<ItemComponent>(target))
                    QueueDel(target);

                RemCompDeferred<MCXenoCorrodingComponent>(target);
                continue;
            }

            if (time < corrosion.NextTick)
                continue;

            corrosion.NextTick = time + TimeSpan.FromSeconds(1);
            var source = TerminatingOrDeleted(corrosion.Source) ? null : corrosion.Source;
            _damage.TryChangeDamage(target, corrosion.Damage, ignoreResistances: true, origin: source);
        }
    }
}
