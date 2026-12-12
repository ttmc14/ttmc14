using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Abilities.Defender.Crest;

namespace Content.Server._MC.AI.Sensors.Xeno;

/// <summary>
/// Reports whether the xeno is holding its defensive crest in place.
/// </summary>
public sealed partial class MCAISensorXenoCrest : MCAISensor<MCAISensorXenoCrest>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.15);
}

public sealed class MCAISensorXenoCrestSystem : MCAISensorSystem<MCAISensorXenoCrest>
{
    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorXenoCrest> args)
    {
        return TryComp<MCXenoCrestComponent>(entity, out var crest) && crest.Lowered;
    }
}
