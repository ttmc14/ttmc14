using Content.Shared._MC.Damage;
using Content.Shared._MC.Mob.Stamina;
using Content.Shared._MC.Spreader;
using Content.Shared._RMC14.Chemistry.Reagent;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.DoAfter;
using Robust.Shared.Audio.Systems;

namespace Content.Shared._MC.Xeno.Abilities.Defiler.Defile;

// TODO: [MC] Use MCXenoAbilitySystem<TComponent, TEvent>
public sealed class MCXenoDefileSystem : MCXenoAbilitySystem
{
    [Dependency] private readonly SharedAudioSystem _audio = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly SharedSolutionContainerSystem _solutionContainer = null!;
    [Dependency] private readonly RMCReagentSystem _reagents = null!;
    [Dependency] private readonly MCStaminaSystem _mcStamina = null!;
    [Dependency] private readonly MCDamageableSystem _mcDamageable = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCXenoDefileComponent, MCXenoDefileActionEvent>(OnAction);
        SubscribeLocalEvent<MCXenoDefileComponent, MCXenoDefileDoAfterEvent>(OnActionDoAfter);
    }

    private void OnAction(Entity<MCXenoDefileComponent> entity, ref MCXenoDefileActionEvent args)
    {
        if (args.Handled || !CanUseAction(entity, args.Action, args.Target))
            return;

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, entity, entity.Comp.Delay, new MCXenoDefileDoAfterEvent(args.Action, EntityManager), entity, args.Target, entity)
        {
            DistanceThreshold = entity.Comp.Range,
            RequireCanInteract = false,
        });
    }

    private void OnActionDoAfter(Entity<MCXenoDefileComponent> entity, ref MCXenoDefileDoAfterEvent args)
    {
        var action = args.GetAction(EntityManager);
        if (args.Handled || args.Target is not {} target || !TryUseAction(entity, action, args.Target))
            return;

        args.Handled = true;

        if (args.Cancelled)
        {
            ActionSetCooldown<MCXenoDefileActionEvent>(entity, action, entity.Comp.FailUseCooldown);
            return;
        }

        _mcStamina.ApplyDamage(target, 50);
        _mcDamageable.AdjustBruteLoss(target, 5);

        AnimateHit(entity, target);

        if (!_solutionContainer.TryGetSolution(target, entity.Comp.Solution, out var solutionEntity, out var solution))
            return;

        var power = 0f;
        for (var i = solution.Contents.Count - 1; i >= 0; i--)
        {
            var quantity = solution.Contents[i];
            if (!entity.Comp.ReagentGroups.Contains(_reagents.Index(quantity.Reagent.Prototype).Group))
                continue;

            power += solution.RemoveReagent(quantity).Float();
        }

        if (power > 0)
        {
            _solutionContainer.UpdateChemicals(solutionEntity.Value);
        }

        _mcDamageable.AdjustToxLoss(target, power);

        ActionStartUseDelay<MCXenoDefileActionEvent>(entity, action);

        var targetCoordinates = Transform(target).Coordinates;
        var smokeUid = ServerSpawn(entity.Comp.SmokeId, targetCoordinates);
        if (!smokeUid.Valid)
            return;

        _audio.PlayPvs(entity.Comp.SmokeEffectSound, targetCoordinates);

        MCXenoHive.SetSameHive(entity.Owner, smokeUid);

        var spreader = EnsureComp<MCEdgeSpreaderComponent>(smokeUid);
        // TODO: [MC] smoke strength
        spreader.Range = int.Max((int) float.Round(power * 0.03f), 1);
        Dirty(smokeUid, spreader);
    }
}
