using System.Linq;
using Content.Server._MC.AI.Actions;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;

namespace Content.Server._MC.AI.Sensors;

/// <summary>
/// Tracks whether an available ability can provide a desired effect.
/// </summary>
public sealed partial class MCAISensorUsableAction : MCAISensor<MCAISensorUsableAction>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.2);

    [DataField(required: true)]
    public string Effect = string.Empty;
}

public sealed class MCAISensorUsableActionSystem : MCAISensorSystem<MCAISensorUsableAction>
{
    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorUsableAction> args)
    {
        var effect = args.Sensor.Effect;
        return entity.Comp.Actions.OfType<MCAIActionUse>().Any(action =>
            action.Effects.TryGetValue(effect, out var applies) && applies &&
            action.RaiseExecutable(EntityManager, entity));
    }
}
