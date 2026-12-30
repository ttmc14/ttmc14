namespace Content.Shared._MC.Xeno.Heal;

/// <summary>
/// Reports the brute and burn damage removed by an active xeno heal.
/// </summary>
[ByRefEvent]
public readonly record struct MCXenoHealedEvent(float Brute, float Burn);
