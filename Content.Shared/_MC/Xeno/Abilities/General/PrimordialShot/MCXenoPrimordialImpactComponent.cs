using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Abilities.General.PrimordialShot;

/// <summary>
/// Supplies the payload for a Primordial missile, steam glob, or gas bomb.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoPrimordialImpactSystem))]
public sealed partial class MCXenoPrimordialImpactComponent : Component
{
    [DataField]
    public bool Steam;

    [DataField]
    public bool Rocket;

    [DataField]
    public EntProtoId? Smoke;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool Spent;
}
