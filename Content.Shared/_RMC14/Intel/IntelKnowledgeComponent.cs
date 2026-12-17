using Robust.Shared.GameStates;

namespace Content.Shared._RMC14.Intel;

/// <summary>
/// Tracks intelligence read by the owner and pending submission.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(IntelSystem))]
public sealed partial class IntelKnowledgeComponent : Component
{
    [DataField("read"), AutoNetworkedField]
    public HashSet<EntityUid> ReadIntel = [];
}
