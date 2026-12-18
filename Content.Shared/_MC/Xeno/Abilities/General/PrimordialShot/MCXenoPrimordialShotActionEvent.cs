using Content.Shared.Actions;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Abilities.General.PrimordialShot;

public sealed partial class MCXenoPrimordialShotActionEvent : WorldTargetActionEvent
{
    [DataField(required: true)]
    public EntProtoId Projectile;

    [DataField]
    public int PlasmaCost;

    [DataField]
    public float HealthAndPlasmaFraction;

    [DataField]
    public TimeSpan Windup;

    [DataField]
    public float Speed = 30f;

    [DataField]
    public float Range = 10f;

    [DataField]
    public bool Throw;
}
