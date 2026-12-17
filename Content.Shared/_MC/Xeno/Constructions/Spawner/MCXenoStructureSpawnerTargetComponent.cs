using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Constructions.Spawner;

/// <summary>
/// Links the current body of a spawned xeno to the structure that counts it towards its population limit.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoStructureSpawnerSystem))]
public sealed partial class MCXenoStructureSpawnerTargetComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid Origin;
}
