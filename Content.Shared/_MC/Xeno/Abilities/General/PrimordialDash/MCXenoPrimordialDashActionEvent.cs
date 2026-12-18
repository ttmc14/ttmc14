using Content.Shared.Actions;

namespace Content.Shared._MC.Xeno.Abilities.General.PrimordialDash;

public sealed partial class MCXenoPrimordialDashActionEvent : WorldTargetActionEvent
{
    [DataField]
    public bool Missile;
}
