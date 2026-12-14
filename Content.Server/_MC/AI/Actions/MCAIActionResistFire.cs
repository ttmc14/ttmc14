using Content.Server.Atmos.EntitySystems;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Modules;
using Content.Shared._RMC14.Atmos;
using Content.Shared.ActionBlocker;
using Content.Shared.Atmos.Components;

namespace Content.Server._MC.AI.Actions;

public sealed partial class MCAIActionResistFire : MCAIAction<MCAIActionResistFire>;

public sealed class MCAIActionResistFireSystem : MCAIActionSystem<MCAIActionResistFire>
{
    [Dependency] private readonly MCAIFireHazardSystem _hazards = null!;
    [Dependency] private readonly ActionBlockerSystem _blocker = null!;
    [Dependency] private readonly FlammableSystem _flammable = null!;
    [Dependency] private readonly SharedRMCFlammableSystem _rmcFlammable = null!;

    protected override bool OnCanExecute(Entity<MCAIAgentComponent> entity, MCAIActionResistFire action)
    {
        return TryComp<FlammableComponent>(entity, out var fire) && fire.OnFire &&
               fire.CanExtinguish && fire.CanResistFire && !_hazards.IsStandingInFire(entity) &&
               (fire.Resisting || _blocker.CanInteract(entity, null));
    }

    protected override MCAIActionStatus OnActionUpdate(Entity<MCAIAgentComponent> entity,
        MCAIActionResistFire action, float frameTime)
    {
        if (!TryComp<FlammableComponent>(entity, out var fire) || !fire.OnFire)
            return MCAIActionStatus.Finished;

        if (_hazards.IsStandingInFire(entity))
            return MCAIActionStatus.Failed;

        if (fire.Resisting)
            return MCAIActionStatus.Running;

        if (!fire.CanExtinguish || !fire.CanResistFire || !_blocker.CanInteract(entity, null))
            return MCAIActionStatus.Failed;

        _rmcFlammable.DoStopDropRollAnimation(entity);
        _flammable.Resist(entity, fire);
        return MCAIActionStatus.Running;
    }
}
