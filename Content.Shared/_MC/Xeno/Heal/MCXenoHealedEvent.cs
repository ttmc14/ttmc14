namespace Content.Shared._MC.Xeno.Heal;

/// <summary>
/// Reports the amount of health restored by an active xeno heal.
/// </summary>
[ByRefEvent]
public readonly record struct MCXenoHealedEvent(float Amount);
