using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Abilities.Boiler.CreateBomb;

namespace Content.Server._MC.AI.Sensors.Xeno;

/// <summary>
/// Reports actual glob ammunition so interrupted preparation cannot authorize a shot.
/// </summary>
public sealed partial class MCAISensorXenoGlob : MCAISensor<MCAISensorXenoGlob>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.2);
}

public sealed class MCAISensorXenoGlobSystem : MCAISensorSystem<MCAISensorXenoGlob>
{
    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorXenoGlob> args)
    {
        return TryComp<MCXenoGlobComponent>(entity, out var glob) && glob.Count > 0;
    }
}
