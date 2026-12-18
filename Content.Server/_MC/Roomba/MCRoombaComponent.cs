namespace Content.Server._MC.Roomba;

/// <summary>
/// Identifies the console receiving items collected by this vacuum.
/// </summary>
[RegisterComponent]
[Access(typeof(MCRoombaSystem))]
public sealed partial class MCRoombaComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Console;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextPickup;
}
