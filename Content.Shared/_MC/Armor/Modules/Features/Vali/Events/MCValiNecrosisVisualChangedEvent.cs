namespace Content.Shared._MC.Armor.Modules.Features.Vali.Events;

/// <summary>
/// Raised on the wearer when a module enters or leaves the dangerous boost stages.
/// </summary>
[ByRefEvent]
public readonly record struct MCValiNecrosisVisualChangedEvent(EntityUid Module, bool Active);
