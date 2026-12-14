using Content.Shared._MC.AI.Modules;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.AI;

/// <summary>
/// Keeps the agent's configured modules and local planning state.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCSharedAISystem), Other = AccessPermissions.ReadExecute)]
public sealed partial class MCAIAgentComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public MCAIPlan Plan = new();

    [ViewVariables(VVAccess.ReadWrite)]
    public MCAIMemory Memory = new();

    [DataField(serverOnly: true), AlwaysPushInheritance]
    public Dictionary<string, ProtoId<MCAIPresetPrototype>> Presets = [];

    [DataField("goals", serverOnly: true), AlwaysPushInheritance]
    public List<MCGoal> InlineGoals = [];

    [ViewVariables(VVAccess.ReadWrite)]
    public List<MCGoal> Goals = [];

    [DataField("actions", serverOnly: true), AlwaysPushInheritance]
    public List<MCAIActionInternal> InlineActions = [];

    [ViewVariables(VVAccess.ReadWrite)]
    public List<MCAIActionInternal> Actions = [];

    [DataField("sensors", serverOnly: true), AlwaysPushInheritance]
    public List<MCAISensorInternal> InlineSensors = [];

    [ViewVariables(VVAccess.ReadWrite)]
    public List<MCAISensorInternal> Sensors = [];
}
