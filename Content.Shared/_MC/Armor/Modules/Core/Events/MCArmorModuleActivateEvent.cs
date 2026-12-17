namespace Content.Shared._MC.Armor.Modules.Core.Events;

/// <summary>
/// Raised on the installed module after its wearer's activation action is validated.
/// </summary>
[ByRefEvent]
public record struct MCArmorModuleActivateEvent(EntityUid User, bool Handled = false);
