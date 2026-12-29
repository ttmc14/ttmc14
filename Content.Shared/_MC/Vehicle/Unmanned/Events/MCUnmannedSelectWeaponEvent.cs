using Content.Shared.Actions;

namespace Content.Shared._MC.Vehicle.Unmanned.Events;

/// <summary>
/// Routes vehicle fire to the weapon that supplied this action.
/// </summary>
public sealed partial class MCUnmannedSelectWeaponEvent : InstantActionEvent;
