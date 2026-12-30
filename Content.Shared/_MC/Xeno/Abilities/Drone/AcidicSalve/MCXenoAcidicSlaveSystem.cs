using Content.Shared._MC.Xeno.Abilities.Drone.EssenceLink;
using Content.Shared._MC.Xeno.Heal;
using Content.Shared._MC.Xeno.Sunder;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.Drone.AcidicSalve;

public sealed partial class MCXenoAcidicSlaveSystem : MCXenoAbilitySystem
{
    private static readonly EntProtoId RegenEffect = "RMCEffectHeal";

    [Dependency] private IGameTiming _timing = null!;
    [Dependency] private MCXenoEssenceLinkSystem _links = null!;
    [Dependency] private SharedAudioSystem _audio = null!;
    [Dependency] private SharedTransformSystem _transform = null!;
    [Dependency] private SharedInteractionSystem _interaction = null!;
    [Dependency] private SharedDoAfterSystem _doAfter = null!;
    [Dependency] private MCXenoHealSystem _mcXenoHeal = null!;
    [Dependency] private MCXenoSunderSystem _mcXenoSunder = null!;

    private bool CanApplySalve(Entity<MCXenoAcidicSalveComponent> drone, EntityUid target) =>
        target != drone.Owner && Targets.IsXeno(target) && !IsDead(target) &&
        _links.IsWithinTileRange(drone, target, drone.Comp.Range) &&
        _interaction.InRangeUnobstructed(_transform.GetMapCoordinates(drone), target, range: 0f,
            predicate: uid => uid == drone.Owner);

    [SubscribeLocalEvent]
    private void OnAction(Entity<MCXenoAcidicSalveComponent> entity, ref MCXenoAcidicSlaveActionEvent args)
    {
        if (args.Handled || _doAfter.GetRunningDoAfter(entity) is not null || !CanApplySalve(entity, args.Target))
            return;

        if (!RMCActions.CanUseActionPopup(entity, args.Action, entity))
            return;

        if (entity.Comp.SavingGrace && _links.IsLinked(entity, args.Target))
        {
            args.Handled = ApplySalve(entity, args.Action, args.Target, true);
            return;
        }

        var ev = new MCXenoAcidicSlaveDoAfterEvent(args.Action, EntityManager);
        var doAfter = new DoAfterArgs(EntityManager, entity, entity.Comp.Delay, ev, entity, args.Target)
        {
            RequireCanInteract = false,
            BreakOnMove = true,
            RangeCheck = false,
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

    [SubscribeLocalEvent]
    private void OnDoAfter(Entity<MCXenoAcidicSalveComponent> entity, ref MCXenoAcidicSlaveDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target || !CanApplySalve(entity, target))
            return;

        args.Handled = ApplySalve(entity, args.GetAction(EntityManager), target, _links.IsLinked(entity, target));
    }

    private bool ApplySalve(Entity<MCXenoAcidicSalveComponent> entity, EntityUid action, EntityUid target, bool linked)
    {
        if (!RMCActions.TryUseAction(entity, action, entity))
            return false;

        if (linked && Net.IsServer)
        {
            var regen = EnsureComp<MCXenoSalveRegenComponent>(target);
            if (_timing.CurTime >= regen.Expires)
            {
                regen.NextPulse = _timing.CurTime + TimeSpan.FromSeconds(2);
            }

            regen.Expires = _timing.CurTime + TimeSpan.FromSeconds(15);
        }

        var value = 50 + _mcXenoHeal.GetRecoveryAura(target) * _mcXenoHeal.GetHealthAlive(target) * 0.01f;

        _mcXenoHeal.Heal(target, value, burnFirst: true);
        _audio.PlayPredicted(entity.Comp.Sound, target, entity);

        ActionStartUseDelay<MCXenoAcidicSlaveActionEvent>(entity);
        ServerSpawnAttachedTo(entity.Comp.EffectProtoId, target);
        return true;
    }

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        if (Net.IsClient)
            return;

        var query = EntityQueryEnumerator<MCXenoSalveRegenComponent>();
        while (query.MoveNext(out var uid, out var regen))
        {
            if (_timing.CurTime >= regen.Expires || IsDead(uid))
            {
                RemComp<MCXenoSalveRegenComponent>(uid);
                continue;
            }

            if (_timing.CurTime < regen.NextPulse)
                continue;

            regen.NextPulse = _timing.CurTime + TimeSpan.FromSeconds(2);
            _mcXenoHeal.HealPassive(uid, _mcXenoHeal.GetHealthAlive(uid) * 0.01f);
            _mcXenoSunder.AddSunder(uid, 1);
            ServerSpawnAttachedTo(RegenEffect, uid);
        }
    }
}
