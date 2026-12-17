namespace Content.Shared._MC.AI;

/// <summary>
/// Initializes mutable agent state independently of the serialized profile.
/// </summary>
public abstract class MCSharedAISystem : EntitySystem
{
    protected static void ResetModules(MCAIAgentComponent agent)
    {
        agent.Goals = [.. agent.InlineGoals];
        agent.Sensors = [.. agent.InlineSensors];
        agent.Actions = [.. agent.InlineActions];
    }
}
