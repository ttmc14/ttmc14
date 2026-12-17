using Content.Shared._RMC14.Movement;
using Content.Shared.Movement.Systems;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;

namespace Content.Shared._MC.StatusEffects.MovementDelay;

public sealed class MCStatusMovementDelaySystem : EntitySystem
{
    [Dependency] private readonly MovementSpeedModifierSystem _movement = null!;
    [Dependency] private readonly TemporarySpeedModifiersSystem _speed = null!;

    /// <inheritdoc />
    public override void Initialize()
    {
        SubscribeLocalEvent<MCStatusMovementDelayComponent, StatusEffectAppliedEvent>(OnApplied);
        SubscribeLocalEvent<MCStatusMovementDelayComponent, StatusEffectRemovedEvent>(OnRemoved);
        SubscribeLocalEvent<MCStatusMovementDelayComponent,
            StatusEffectRelayedEvent<RefreshMovementSpeedModifiersEvent>>(OnRefreshSpeed);
    }

    private void OnApplied(Entity<MCStatusMovementDelayComponent> entity, ref StatusEffectAppliedEvent args)
    {
        _movement.RefreshMovementSpeedModifiers(args.Target);
    }

    private void OnRemoved(Entity<MCStatusMovementDelayComponent> entity, ref StatusEffectRemovedEvent args)
    {
        // The status is still in the container during removal.
        entity.Comp.Removing = true;
        _movement.RefreshMovementSpeedModifiers(args.Target);
    }

    private void OnRefreshSpeed(
        Entity<MCStatusMovementDelayComponent> entity,
        ref StatusEffectRelayedEvent<RefreshMovementSpeedModifiersEvent> args)
    {
        if (entity.Comp.Removing
            || !TryComp<StatusEffectComponent>(entity, out var effect)
            || effect.AppliedTo is not { } target
            || _speed.CalculateSpeedModifier(target, entity.Comp.Delay) is not { } multiplier)
            return;

        args.Args.ModifySpeed(multiplier, multiplier);
    }
}
