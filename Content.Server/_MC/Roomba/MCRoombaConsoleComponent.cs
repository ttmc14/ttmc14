using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._MC.Roomba;

/// <summary>
/// Stores recovered items independently of the active vacuum.
/// </summary>
[RegisterComponent]
[Access(typeof(MCRoombaSystem))]
public sealed partial class MCRoombaConsoleComponent : Component
{
    [DataField]
    public EntProtoId Robot = "MCRoomba";

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Active;

    [ViewVariables(VVAccess.ReadWrite)]
    public Container Bin = default!;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan ReplaceAt;

    [ViewVariables(VVAccess.ReadWrite)]
    public HashSet<EntProtoId> Excluded = [];

    [ViewVariables(VVAccess.ReadWrite)]
    public bool ExcludeUnmarked;
}
