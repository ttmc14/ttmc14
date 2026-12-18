using System.Numerics;
using Content.Shared.Roles;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Valhalla;

/// <summary>
/// Defines the selectable training roles and the deployment positions of a Valhalla console.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCValhallaConsoleSystem))]
public sealed partial class MCValhallaConsoleComponent : Component
{
    [DataField]
    public List<ProtoId<JobPrototype>> Marines = [];

    [DataField]
    public List<EntProtoId> Xenos = [];

    [DataField]
    public Vector2 PlayerOffset;

    [DataField]
    public Vector2 TargetOffset;
}
