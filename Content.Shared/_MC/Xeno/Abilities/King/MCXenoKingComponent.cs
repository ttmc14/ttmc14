using Content.Shared.DoAfter;
using Robust.Shared.GameStates;
using Robust.Shared.Map;

namespace Content.Shared._MC.Xeno.Abilities.King;

/// <summary>
/// Tracks windups and the active Zero-Form beam of the base King.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCXenoKingSystem))]
public sealed partial class MCXenoKingComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public bool MovementLocked;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? WindupAction;

    [ViewVariables(VVAccess.ReadWrite)]
    public DoAfterId? SummonWindup;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? BeamAction;

    [ViewVariables(VVAccess.ReadWrite)]
    public MapCoordinates BeamOrigin;

    [ViewVariables(VVAccess.ReadWrite)]
    public Angle BeamHeading;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextBeamPulse;
}
