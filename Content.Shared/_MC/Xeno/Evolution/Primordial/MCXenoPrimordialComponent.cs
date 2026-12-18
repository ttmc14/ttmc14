using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Evolution.Primordial;

/// <summary>
/// Lists the actions the strain gains when its hive unlocks the relevant Primordial tier.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoPrimordialSystem))]
public sealed partial class MCXenoPrimordialComponent : Component
{
    [DataField(required: true)]
    public int Tier;

    [DataField(required: true)]
    public List<EntProtoId> Actions = [];

    [ViewVariables(VVAccess.ReadWrite)]
    public List<EntityUid> Granted = [];
}
