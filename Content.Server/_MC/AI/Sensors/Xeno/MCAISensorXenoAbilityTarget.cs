using System.Numerics;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Abilities.Sentinel.ToxicStacks;
using Content.Shared.Atmos.Components;
using Robust.Shared.Map;
using Robust.Shared.Physics.Systems;

namespace Content.Server._MC.AI.Sensors.Xeno;

/// <summary>
/// Checks whether the selected opponent is a viable target for a caste ability.
/// </summary>
public sealed partial class MCAISensorXenoAbilityTarget : MCAISensor<MCAISensorXenoAbilityTarget>
{
    [DataField(required: true)]
    public string TargetKey = string.Empty;

    [DataField]
    public float ChargeRange;

    [DataField]
    public float ChargeWindup = 0.5f;

    [DataField]
    public bool RequiresToxin;

    [DataField]
    public bool RequiresFireStacks;

    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.15);
}

public sealed class MCAISensorXenoAbilityTargetSystem : MCAISensorSystem<MCAISensorXenoAbilityTarget>
{
    [Dependency] private readonly SharedPhysicsSystem _physics = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly MCXenoToxicStacksSystem _toxic = null!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorXenoAbilityTarget> args)
    {
        var sensor = args.Sensor;
        if (!args.Memory.ContainerTryGet<EntityUid>(sensor.TargetKey, out var target))
            return false;

        if (sensor.RequiresToxin && _toxic.Get(target) == 0)
            return false;

        if (sensor.RequiresFireStacks && (!TryComp<FlammableComponent>(target, out var fire) || fire.FireStacks <= 0))
            return false;

        if (sensor.ChargeRange <= 0f)
            return true;

        if (!Ai.InReach(entity, target, sensor.ChargeRange))
            return false;

        var targetPosition = _transform.GetMapCoordinates(target);
        var source = _transform.GetMapCoordinates(entity);
        var predictedTarget = targetPosition.Position + _physics.GetMapLinearVelocity(target) * sensor.ChargeWindup;
        var range = sensor.ChargeRange;
        return source.MapId == targetPosition.MapId &&
               Vector2.DistanceSquared(source.Position, predictedTarget) <= range * range &&
               Ai.InReach(entity, _transform.ToCoordinates(new MapCoordinates(predictedTarget, source.MapId)), range);
    }
}
