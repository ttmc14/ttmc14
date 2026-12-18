using Content.Shared._MC.Xeno.Abilities.Drone.EssenceLink;
using Content.Shared._MC.Xeno.Heal;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Sunder;
using Content.Shared._RMC14.Atmos;
using Content.Shared.Coordinates;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.Drone.AcidicSalve;

public sealed class MCXenoAcidicSlaveSystem : MCXenoAbilitySystem
{
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly MCXenoEssenceLinkSystem _links = null!;
    [Dependency] private readonly MobStateSystem _mobState = null!;

    [Dependency] private readonly SharedAudioSystem _audio = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly SharedRMCFlammableSystem _flammable = null!;

    [Dependency] private readonly MCSharedXenoHiveSystem _mcXenoHive = null!;
    [Dependency] private readonly MCXenoHealSystem _mcXenoHeal = null!;
    [Dependency] private readonly MCXenoSunderSystem _mcXenoSunder = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCXenoAcidicSalveComponent, MCXenoAcidicSlaveActionEvent>(OnAction);
        SubscribeLocalEvent<MCXenoAcidicSalveComponent, MCXenoAcidicSlaveDoAfterEvent>(OnDoAfter);
    }

    private bool CanApplySalve(Entity<MCXenoAcidicSalveComponent> drone, EntityUid target) =>
        !_mobState.IsDead(target) && !_flammable.IsOnFire(target) &&
        _mcXenoHive.FromSameHive(drone.Owner, target) &&
        _interaction.InRangeUnobstructed(drone.Owner, target, drone.Comp.Range);

    private void OnAction(Entity<MCXenoAcidicSalveComponent> entity, ref MCXenoAcidicSlaveActionEvent args)
    {
        if (args.Handled || !CanApplySalve(entity, args.Target))
            return;

        if (!RMCActions.CanUseActionPopup(entity, args.Action, entity))
            return;

        if (_links.IsLinked(entity, args.Target))
        {
            args.Handled = ApplySalve(entity, args.Action, args.Target, true);
            return;
        }

        var ev = new MCXenoAcidicSlaveDoAfterEvent(args.Action, EntityManager);
        var doAfter = new DoAfterArgs(EntityManager, entity, entity.Comp.Delay, ev, entity, args.Target)
        {
            RequireCanInteract = false,
            DistanceThreshold = entity.Comp.Range,
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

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
            regen.NextPulse = _timing.CurTime + TimeSpan.FromSeconds(2);
            regen.Expires = _timing.CurTime + TimeSpan.FromSeconds(15);
        }

        var value = 50 + _mcXenoHeal.GetRecoveryAura(target) * _mcXenoHeal.GetMaxHealth(target) * 0.01f;

        _mcXenoHeal.Heal(target, value);
        _mcXenoSunder.AddSunder(target, -value * 0.1f);
        _audio.PlayPredicted(entity.Comp.Sound, entity, entity);

        ActionStartUseDelay<MCXenoAcidicSlaveActionEvent>(entity);
        ServerSpawnAttachedTo(entity.Comp.EffectProtoId, target.ToCoordinates());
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
                RemCompDeferred<MCXenoSalveRegenComponent>(uid);
                continue;
            }

            if (_timing.CurTime < regen.NextPulse)
                continue;

            regen.NextPulse = _timing.CurTime + TimeSpan.FromSeconds(2);
            _mcXenoHeal.HealPassive(uid, _mcXenoHeal.GetHealthAlive(uid) * 0.01f);
            _mcXenoSunder.AddSunder(uid, -1);
        }
    }
}
