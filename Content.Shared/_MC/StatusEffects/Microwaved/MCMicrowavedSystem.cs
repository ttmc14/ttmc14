using Content.Shared._MC.Damage;
using Content.Shared._RMC14.Stun;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Systems;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._MC.StatusEffects.Microwaved;

public sealed class MCMicrowavedSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCDamageableSystem _damageable = null!;
    [Dependency] private readonly MobStateSystem _mobState = null!;

    /// <inheritdoc />
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCMicrowavedComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<MCMicrowavedComponent, StatusEffectTimeUpdatedEvent>(OnTimeUpdated);
    }

    private void OnStartup(Entity<MCMicrowavedComponent> entity, ref ComponentStartup args)
    {
        if (_net.IsClient || !entity.Comp.DelayFirstTick)
            return;

        entity.Comp.TickNext = _timing.CurTime + entity.Comp.TickDelay;
    }

    private void OnTimeUpdated(Entity<MCMicrowavedComponent> entity, ref StatusEffectTimeUpdatedEvent args)
    {
        if (_net.IsClient)
            return;

        var stacks = int.Min(entity.Comp.Stacks + entity.Comp.StacksPerApplication, entity.Comp.MaxStacks);
        if (stacks == entity.Comp.Stacks)
            return;

        entity.Comp.Stacks = stacks;
        DirtyField(entity, entity.Comp, nameof(MCMicrowavedComponent.Stacks));
    }

    /// <inheritdoc />
    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<MCMicrowavedComponent, StatusEffectComponent>();
        while (query.MoveNext(out _, out var component, out var effectComponent))
        {
            if (component.TickNext > _timing.CurTime || effectComponent.EndEffectTime <= _timing.CurTime)
                continue;

            component.TickNext = component.TickDelay + _timing.CurTime;
            if (effectComponent.AppliedTo is not { } target || _mobState.IsDead(target))
                continue;

            var humanoidSize = TryComp<RMCSizeComponent>(target, out var size)
                ? size.Size <= RMCSizes.Humanoid
                : HasComp<HumanoidAppearanceComponent>(target);
            var multiplier = humanoidSize ? component.HumanDamageMultiplier : 1f;
            _damageable.AdjustDamage(target, component.Damage * (component.Stacks * multiplier));
        }
    }
}
