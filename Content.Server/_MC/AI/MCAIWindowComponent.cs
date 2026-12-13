namespace Content.Server._MC.AI;

/// <summary>
/// Identifies windows and frames that xenos can consider for clearing a route.
/// </summary>
[RegisterComponent]
[Access(typeof(MCAIDemolitionSystem))]
public sealed partial class MCAIWindowComponent : Component;
